using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using Microsoft.Extensions.AI;

namespace MafOrchestrator.Server.Adapters.Outbound.Tools;

public sealed class BuiltInToolCatalog : IBuiltInToolCatalog
{
    private static readonly AIFunction[] Functions =
    [
        AIFunctionFactory.Create(GetCurrentDateTime, "current_datetime",
            "Returns the current UTC timestamp and optionally converts it to an IANA/Windows timezone."),
        AIFunctionFactory.Create(EvaluateMath, "math_evaluator",
            "Safely evaluates mathematical expressions supporting +, -, *, /, %, ^, parentheses, sqrt, abs, round, min, max, pow, pi, and e."),
        AIFunctionFactory.Create(GenerateUuid, "uuid_generator",
            "Generates a new cryptographically random UUID (v4).")
    ];

    private static readonly IReadOnlyList<BuiltInToolDescriptor> Descriptors =
    [
        ToDescriptor(Functions[0], "Current Date & Time"),
        ToDescriptor(Functions[1], "Math Evaluator"),
        ToDescriptor(Functions[2], "UUID Generator")
    ];

    public IReadOnlyList<BuiltInToolDescriptor> List() => Descriptors;

    public static AIFunction? CreateFunction(string name)
        => Functions.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));

    private static BuiltInToolDescriptor ToDescriptor(AIFunction fn, string displayName)
        => new(fn.Name, displayName, fn.Description, fn.JsonSchema.GetRawText());

    private static string GetCurrentDateTime(
        [Description("Optional timezone ID (e.g., UTC, America/New_York, America/Sao_Paulo).")] string? timezone = null)
    {
        var utcNow = DateTimeOffset.UtcNow;
        if (string.IsNullOrWhiteSpace(timezone))
            return JsonSerializer.Serialize(new { utc = utcNow.ToString("O", CultureInfo.InvariantCulture), unixSeconds = utcNow.ToUnixTimeSeconds() });

        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(timezone.Trim());
            var local = TimeZoneInfo.ConvertTime(utcNow, tz);
            return JsonSerializer.Serialize(new { utc = utcNow.ToString("O", CultureInfo.InvariantCulture), timezone = tz.Id, local = local.ToString("O", CultureInfo.InvariantCulture) });
        }
        catch (TimeZoneNotFoundException)
        {
            return JsonSerializer.Serialize(new { error = $"Unknown timezone '{timezone}'.", utc = utcNow.ToString("O", CultureInfo.InvariantCulture) });
        }
    }

    private static string EvaluateMath(
        [Description("Mathematical expression to evaluate, e.g. '(125 * 0.15) + sqrt(144)'.")] string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return JsonSerializer.Serialize(new { error = "Expression is required." });

        try
        {
            return JsonSerializer.Serialize(new { expression, result = SafeMathParser.Evaluate(expression) });
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new { expression, error = ex.Message });
        }
    }

    private static string GenerateUuid() => JsonSerializer.Serialize(new { uuid = Guid.NewGuid().ToString("D") });
}

public static class SafeMathParser
{
    public static double Evaluate(string expression)
    {
        var parser = new Parser(expression);
        var value = parser.ParseExpression();
        parser.EnsureEnd();
        if (double.IsNaN(value) || double.IsInfinity(value))
            throw new InvalidOperationException("Expression evaluated to a non-finite number.");
        return value;
    }

    private ref struct Parser(string input)
    {
        private readonly string _input = input;
        private int _pos = 0;

        public void EnsureEnd()
        {
            SkipWs();
            if (_pos < _input.Length) throw new FormatException($"Unexpected token '{_input[_pos]}' at position {_pos}.");
        }

        public double ParseExpression()
        {
            var left = ParseTerm();
            while (true)
            {
                SkipWs();
                if (Match('+')) left += ParseTerm();
                else if (Match('-')) left -= ParseTerm();
                else return left;
            }
        }

        private double ParseTerm()
        {
            var left = ParsePower();
            while (true)
            {
                SkipWs();
                if (Match('*')) left *= ParsePower();
                else if (Match('/')) { var r = ParsePower(); left = r == 0 ? throw new DivideByZeroException("Division by zero.") : left / r; }
                else if (Match('%')) { var r = ParsePower(); left = r == 0 ? throw new DivideByZeroException("Modulo by zero.") : left % r; }
                else return left;
            }
        }

        private double ParsePower()
        {
            var b = ParseUnary();
            SkipWs();
            return Match('^') ? Math.Pow(b, ParsePower()) : b;
        }

        private double ParseUnary()
        {
            SkipWs();
            if (Match('+')) return ParseUnary();
            if (Match('-')) return -ParseUnary();
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            SkipWs();
            if (Match('('))
            {
                var inner = ParseExpression();
                SkipWs();
                if (!Match(')')) throw new FormatException("Missing closing parenthesis ')'.");
                return inner;
            }

            if (_pos < _input.Length && (char.IsDigit(_input[_pos]) || _input[_pos] == '.'))
            {
                var start = _pos;
                while (_pos < _input.Length && (char.IsDigit(_input[_pos]) || _input[_pos] == '.')) _pos++;
                return double.TryParse(_input[start.._pos], NumberStyles.Float, CultureInfo.InvariantCulture, out var num)
                    ? num
                    : throw new FormatException($"Invalid number '{_input[start.._pos]}'.");
            }

            if (_pos < _input.Length && char.IsLetter(_input[_pos]))
            {
                var start = _pos;
                while (_pos < _input.Length && (char.IsLetterOrDigit(_input[_pos]) || _input[_pos] == '_')) _pos++;
                var ident = _input[start.._pos].ToLowerInvariant();
                SkipWs();

                if (!Match('('))
                    return ident switch { "pi" => Math.PI, "e" => Math.E, _ => throw new FormatException($"Unknown identifier '{ident}'.") };

                var args = new List<double>();
                SkipWs();
                if (!Match(')'))
                {
                    do { args.Add(ParseExpression()); SkipWs(); } while (Match(','));
                    if (!Match(')')) throw new FormatException($"Missing closing parenthesis for '{ident}'.");
                }

                return ident switch
                {
                    "sqrt" when args.Count == 1 => Math.Sqrt(args[0]),
                    "abs" when args.Count == 1 => Math.Abs(args[0]),
                    "round" when args.Count == 1 => Math.Round(args[0]),
                    "round" when args.Count == 2 => Math.Round(args[0], (int)args[1]),
                    "floor" when args.Count == 1 => Math.Floor(args[0]),
                    "ceil" when args.Count == 1 => Math.Ceiling(args[0]),
                    "min" when args.Count >= 1 => args.Min(),
                    "max" when args.Count >= 1 => args.Max(),
                    "pow" when args.Count == 2 => Math.Pow(args[0], args[1]),
                    _ => throw new FormatException($"Unknown function or invalid argument count for '{ident}'.")
                };
            }

            throw new FormatException($"Unexpected end of expression at position {_pos}.");
        }

        private void SkipWs() { while (_pos < _input.Length && char.IsWhiteSpace(_input[_pos])) _pos++; }
        private bool Match(char c) { if (_pos < _input.Length && _input[_pos] == c) { _pos++; return true; } return false; }
    }
}
