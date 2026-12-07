using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;

namespace MafOrchestrator.Server.Adapters.Inbound.Http;

public static class ChannelEndpoints
{
    public static void MapChannelEndpoints(this IEndpointRouteBuilder app)
    {
        var channels = app.MapGroup("/api/channels").WithTags("Messaging Channels");

        channels.MapGet("/", async (IChannelUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.ListAsync(ct)));

        channels.MapGet("/{id:guid}", async (Guid id, IChannelUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.GetAsync(id, ct)));

        channels.MapPost("/", async (UpsertChannelRequest req, IChannelUseCase useCase, CancellationToken ct) =>
        {
            var created = await useCase.CreateAsync(req, ct);
            return Results.Created($"/api/channels/{created.Id}", created);
        });

        channels.MapPut("/{id:guid}", async (Guid id, UpsertChannelRequest req, IChannelUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.UpdateAsync(id, req, ct)));

        channels.MapDelete("/{id:guid}", async (Guid id, IChannelUseCase useCase, CancellationToken ct)
            => await useCase.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        channels.MapPost("/{id:guid}/simulate", async (
            Guid id,
            SimulateChannelRequest req,
            IChannelUseCase useCase,
            CancellationToken ct)
            => Results.Ok(await useCase.SimulateAsync(id, req, ct)));

        // Public Inbound Webhook Endpoint for Chatwoot, WhatsApp bridges, Slack, or custom systems
        app.MapPost("/api/v1/channels/{slug}/webhook", async (
            string slug,
            HttpContext http,
            IChannelUseCase useCase,
            CancellationToken ct) =>
        {
            using var reader = new StreamReader(http.Request.Body);
            var rawBody = await reader.ReadToEndAsync(ct);

            var secret = ExtractWebhookSecret(http.Request);
            var result = await useCase.HandleWebhookAsync(slug, secret, rawBody, ct);

            return string.Equals(result.Status, "queued", StringComparison.OrdinalIgnoreCase)
                ? Results.Accepted(value: result)
                : Results.Ok(result);
        }).WithTags("Messaging Channels");
    }

    private static string? ExtractWebhookSecret(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-Webhook-Secret", out var headerVal) && !string.IsNullOrWhiteSpace(headerVal))
        {
            return headerVal.ToString();
        }

        if (request.Query.TryGetValue("secret", out var queryVal) && !string.IsNullOrWhiteSpace(queryVal))
        {
            return queryVal.ToString();
        }

        return null;
    }
}
