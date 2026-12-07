using System.Text.Json;
using System.Text.Json.Serialization;
using MafOrchestrator.Core.Ports.Contracts;

namespace MafOrchestrator.Server.Adapters.Inbound.Http;

internal static class SseWriter
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static async Task WriteStreamAsync(
        HttpContext context,
        IAsyncEnumerable<ExecutionStreamEvent> stream,
        CancellationToken ct)
    {
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "text/event-stream; charset=utf-8";
        context.Response.Headers.CacheControl = "no-cache, no-store";
        context.Response.Headers["X-Accel-Buffering"] = "no";

        try
        {
            await foreach (var ev in stream.WithCancellation(ct))
            {
                var json = JsonSerializer.Serialize(ev, JsonOptions);
                await context.Response.WriteAsync($"event: {ev.Type}\ndata: {json}\n\n", ct);
                await context.Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Client disconnected cleanly
        }
        catch (Exception ex)
        {
            var errEvent = new ExecutionStreamEvent(Type: "error", Code: "stream_error", Message: ex.Message);
            var json = JsonSerializer.Serialize(errEvent, JsonOptions);
            await context.Response.WriteAsync($"event: error\ndata: {json}\n\n", CancellationToken.None);
            await context.Response.Body.FlushAsync(CancellationToken.None);
        }
    }
}
