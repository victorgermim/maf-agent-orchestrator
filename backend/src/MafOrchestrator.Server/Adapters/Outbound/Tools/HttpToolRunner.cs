using System.Diagnostics;
using System.Text;
using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Server.Adapters.Outbound.Security;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace MafOrchestrator.Server.Adapters.Outbound.Tools;

public sealed class HttpToolRunner(
    IHttpClientFactory httpClientFactory,
    IOptions<SecurityOptions> securityOptions) : IHttpToolRunner
{
    public const string HttpClientName = "DynamicHttpTools";

    public async Task<HttpToolExecutionResult> ExecuteAsync(
        HttpToolDefinition tool,
        AuthConfigPayload? decryptedAuth,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var resolvedArgs = ResolveArguments(tool, arguments);
            var urlString = HttpTemplateHelper.SubstituteText(tool.UrlTemplate, resolvedArgs, urlEncodeValues: true);
            var uriBuilder = new UriBuilder(urlString);

            if (tool.QueryParams.Count > 0)
            {
                var queryParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(uriBuilder.Query))
                {
                    queryParts.Add(uriBuilder.Query.TrimStart('?'));
                }

                foreach (var qp in tool.QueryParams.Where(q => !string.IsNullOrWhiteSpace(q.Key)))
                {
                    var val = HttpTemplateHelper.SubstituteText(qp.Value ?? string.Empty, resolvedArgs, urlEncodeValues: false);
                    if (!string.IsNullOrEmpty(val))
                    {
                        queryParts.Add($"{Uri.EscapeDataString(qp.Key.Trim())}={Uri.EscapeDataString(val)}");
                    }
                }

                uriBuilder.Query = string.Join("&", queryParts);
            }

            var method = HttpTemplateHelper.ToHttpMethod(tool.Method);
            using var request = new HttpRequestMessage(method, uriBuilder.Uri);
            HttpTemplateHelper.ApplyAuthHeadersAndQuery(request, uriBuilder, tool.AuthType, decryptedAuth);
            request.RequestUri = uriBuilder.Uri;

            await HttpTemplateHelper.EnsureTargetAllowedAsync(
                request.RequestUri,
                securityOptions.Value.AllowPrivateNetworkTargets,
                ct);

            foreach (var h in tool.Headers.Where(x => !string.IsNullOrWhiteSpace(x.Key)))
            {
                request.Headers.TryAddWithoutValidation(
                    h.Key.Trim(),
                    HttpTemplateHelper.SubstituteText(h.Value ?? string.Empty, resolvedArgs, urlEncodeValues: false));
            }

            if (method != HttpMethod.Get && method != HttpMethod.Delete)
            {
                if (!string.IsNullOrWhiteSpace(tool.BodyTemplate))
                {
                    var body = HttpTemplateHelper.SubstituteJsonBody(tool.BodyTemplate, resolvedArgs);
                    request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                }
                else if (resolvedArgs.Count > 0)
                {
                    request.Content = new StringContent(JsonSerializer.Serialize(resolvedArgs), Encoding.UTF8, "application/json");
                }
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(tool.TimeoutSeconds, 1, 120)));

            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);

            var (bodyText, truncated) = await ReadBoundedBodyAsync(response.Content, tool.MaxResponseBytes, timeoutCts.Token);
            sw.Stop();

            var status = (int)response.StatusCode;
            return new HttpToolExecutionResult(
                response.IsSuccessStatusCode,
                status,
                sw.ElapsedMilliseconds,
                response.Content.Headers.ContentType?.MediaType,
                bodyText,
                truncated,
                response.IsSuccessStatusCode ? null : $"HTTP {status} {response.ReasonPhrase}");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            sw.Stop();
            return new HttpToolExecutionResult(false, null, sw.ElapsedMilliseconds, null, string.Empty, false,
                $"Request timed out after {tool.TimeoutSeconds}s.");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new HttpToolExecutionResult(false, null, sw.ElapsedMilliseconds, null, string.Empty, false, ex.Message);
        }
    }

    private static Dictionary<string, object?> ResolveArguments(
        HttpToolDefinition tool,
        IReadOnlyDictionary<string, object?> input)
    {
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in input)
        {
            result[kv.Key] = UnwrapJsonElement(kv.Value);
        }

        foreach (var p in tool.Parameters)
        {
            if (!result.ContainsKey(p.Name) && !string.IsNullOrWhiteSpace(p.DefaultValue))
            {
                result[p.Name] = p.DefaultValue;
            }
        }

        return result;
    }

    private static object? UnwrapJsonElement(object? value) => value is not JsonElement je ? value : je.ValueKind switch
    {
        JsonValueKind.String => je.GetString(),
        JsonValueKind.Number when je.TryGetInt64(out var l) => l,
        JsonValueKind.Number => je.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => je
    };

    private static async Task<(string Body, bool Truncated)> ReadBoundedBodyAsync(
        HttpContent content,
        int maxBytes,
        CancellationToken ct)
    {
        var limit = Math.Clamp(maxBytes, 1024, 1_048_576);
        await using var stream = await content.ReadAsStreamAsync(ct);
        var buffer = new byte[limit + 1];
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(totalRead, buffer.Length - totalRead), ct);
            if (read == 0) break;
            totalRead += read;
        }

        return (Encoding.UTF8.GetString(buffer, 0, Math.Min(totalRead, limit)), totalRead > limit);
    }
}

public sealed class HttpApiAIFunction(
    HttpToolDefinition tool,
    AuthConfigPayload? decryptedAuth,
    IHttpToolRunner runner,
    IReadOnlyDictionary<string, string>? defaultContext = null) : AIFunction
{
    private readonly JsonElement _schema = JsonSchemaBuilder.BuildFromParameters(tool.Parameters);

    public override string Name => tool.Name;
    public override string Description => tool.Description;
    public override JsonElement JsonSchema => _schema;

    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (defaultContext is not null)
        {
            foreach (var kv in defaultContext) dict[kv.Key] = kv.Value;
        }

        foreach (var kv in arguments)
        {
            if (kv.Value is not null) dict[kv.Key] = kv.Value;
        }

        var res = await runner.ExecuteAsync(tool, decryptedAuth, dict, cancellationToken);
        return JsonSerializer.Serialize(new
        {
            success = res.Success,
            statusCode = res.StatusCode,
            durationMs = res.DurationMs,
            truncated = res.Truncated,
            error = res.Error,
            body = TryParseJsonOrRaw(res.Body)
        });
    }

    private static object? TryParseJsonOrRaw(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return body;
        }
    }
}
