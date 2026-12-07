using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using MafOrchestrator.Core.Ports.Contracts;
using Microsoft.Extensions.AI;

namespace MafOrchestrator.Server.Adapters.Outbound.Tools;

/// <summary>
/// Decorates any <see cref="AIFunction"/> (HTTP, MCP, or Built-in) to emit real-time
/// tool_call and tool_result telemetry into the active execution stream.
/// </summary>
public sealed class ObservingAIFunction(
    AIFunction inner,
    string agentKey,
    string source,
    ChannelWriter<ExecutionStreamEvent> events,
    List<ToolTraceItem> traceCollector) : AIFunction
{
    public override string Name => inner.Name;
    public override string Description => inner.Description;
    public override JsonElement JsonSchema => inner.JsonSchema;
    public override JsonElement? ReturnJsonSchema => inner.ReturnJsonSchema;

    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        var callId = Guid.NewGuid().ToString("N")[..12];
        var argsJson = JsonSerializer.Serialize(arguments);

        events.TryWrite(new ExecutionStreamEvent(
            Type: "tool_call",
            AgentKey: agentKey,
            CallId: callId,
            ToolName: inner.Name,
            Source: source,
            ArgumentsJson: argsJson));

        var sw = Stopwatch.StartNew();
        try
        {
            var result = await inner.InvokeAsync(arguments, cancellationToken);
            sw.Stop();

            var preview = FormatPreview(result);
            var trace = new ToolTraceItem(callId, agentKey, inner.Name, source, argsJson, true, sw.ElapsedMilliseconds, preview);
            lock (traceCollector)
            {
                traceCollector.Add(trace);
            }

            events.TryWrite(new ExecutionStreamEvent(
                Type: "tool_result",
                AgentKey: agentKey,
                CallId: callId,
                ToolName: inner.Name,
                Source: source,
                Success: true,
                DurationMs: sw.ElapsedMilliseconds,
                ResultPreview: preview));

            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            var errorPreview = ex.Message;
            var trace = new ToolTraceItem(callId, agentKey, inner.Name, source, argsJson, false, sw.ElapsedMilliseconds, errorPreview);
            lock (traceCollector)
            {
                traceCollector.Add(trace);
            }

            events.TryWrite(new ExecutionStreamEvent(
                Type: "tool_result",
                AgentKey: agentKey,
                CallId: callId,
                ToolName: inner.Name,
                Source: source,
                Success: false,
                DurationMs: sw.ElapsedMilliseconds,
                ResultPreview: errorPreview));

            throw;
        }
    }

    private static string FormatPreview(object? result)
    {
        if (result is null) return "null";
        var text = result is string s ? s : JsonSerializer.Serialize(result);
        return text.Length <= 2000 ? text : text[..2000] + "... (truncated)";
    }
}
