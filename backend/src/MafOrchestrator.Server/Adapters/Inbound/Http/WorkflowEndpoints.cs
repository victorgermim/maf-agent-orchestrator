using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;

namespace MafOrchestrator.Server.Adapters.Inbound.Http;

public static class WorkflowEndpoints
{
    public static void MapWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        var workflows = app.MapGroup("/api/workflows").WithTags("Workflows & Studio");

        workflows.MapGet("/", async (IWorkflowUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.ListAsync(ct)));

        workflows.MapGet("/{id:guid}", async (Guid id, IWorkflowUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.GetAsync(id, ct)));

        workflows.MapPost("/", async (UpsertWorkflowRequest req, IWorkflowUseCase useCase, CancellationToken ct) =>
        {
            var created = await useCase.CreateAsync(req, ct);
            return Results.Created($"/api/workflows/{created.Id}", created);
        });

        workflows.MapPut("/{id:guid}", async (Guid id, UpsertWorkflowRequest req, IWorkflowUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.UpdateAsync(id, req, ct)));

        workflows.MapDelete("/{id:guid}", async (Guid id, IWorkflowUseCase useCase, CancellationToken ct)
            => await useCase.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        // Immutable Releases
        workflows.MapGet("/{id:guid}/releases", async (Guid id, IWorkflowUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.ListReleasesAsync(id, ct)));

        workflows.MapPost("/{id:guid}/releases", async (Guid id, CreateReleaseRequest req, IWorkflowUseCase useCase, CancellationToken ct) =>
        {
            var release = await useCase.CreateReleaseAsync(id, req, ct);
            return Results.Created($"/api/workflows/{id}/releases/{release.Id}", release);
        });

        workflows.MapPost("/{id:guid}/releases/{releaseId:guid}/activate", async (
            Guid id,
            Guid releaseId,
            IWorkflowUseCase useCase,
            CancellationToken ct)
            => Results.Ok(await useCase.ActivateReleaseAsync(id, releaseId, ct)));

        // Optional Workflow API Key
        workflows.MapPost("/{id:guid}/api-key", async (Guid id, IWorkflowUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.GenerateApiKeyAsync(id, ct)));

        workflows.MapDelete("/{id:guid}/api-key", async (Guid id, IWorkflowUseCase useCase, CancellationToken ct) =>
        {
            await useCase.RevokeApiKeyAsync(id, ct);
            return Results.NoContent();
        });

        // Sessions
        workflows.MapGet("/{id:guid}/sessions", async (Guid id, IChatOrchestrationUseCase chat, CancellationToken ct)
            => Results.Ok(await chat.ListSessionsAsync(id, ct)));

        workflows.MapDelete("/{id:guid}/sessions/{sessionId:guid}", async (
            Guid id,
            Guid sessionId,
            IChatOrchestrationUseCase chat,
            CancellationToken ct)
            => await chat.DeleteSessionAsync(id, sessionId, ct) ? Results.NoContent() : Results.NotFound());

        // Studio Sandbox Chat
        workflows.MapPost("/{id:guid}/sandbox/chat", async (
            Guid id,
            ChatRequest req,
            IChatOrchestrationUseCase chat,
            CancellationToken ct)
            => Results.Ok(await chat.RunSandboxAsync(id, req, ct)));

        workflows.MapPost("/{id:guid}/sandbox/chat/stream", async (
            Guid id,
            ChatRequest req,
            HttpContext http,
            IChatOrchestrationUseCase chat,
            CancellationToken ct) =>
        {
            var stream = chat.RunSandboxStreamAsync(id, req, ct);
            await SseWriter.WriteStreamAsync(http, stream, ct);
        });

        // Public Deployed Runtime API (consumed by external apps using workflow slug + optional X-API-Key / Bearer)
        var runtime = app.MapGroup("/api/v1/workflows").WithTags("Deployed Runtime API");

        runtime.MapPost("/{slug}/chat", async (
            string slug,
            ChatRequest req,
            HttpContext http,
            IChatOrchestrationUseCase chat,
            CancellationToken ct) =>
        {
            var apiKey = ExtractApiKey(http.Request);
            return Results.Ok(await chat.RunLiveAsync(slug, apiKey, req, ct));
        });

        runtime.MapPost("/{slug}/chat/stream", async (
            string slug,
            ChatRequest req,
            HttpContext http,
            IChatOrchestrationUseCase chat,
            CancellationToken ct) =>
        {
            var apiKey = ExtractApiKey(http.Request);
            var stream = chat.RunLiveStreamAsync(slug, apiKey, req, ct);
            await SseWriter.WriteStreamAsync(http, stream, ct);
        });
    }

    private static string? ExtractApiKey(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-API-Key", out var headerVal) && !string.IsNullOrWhiteSpace(headerVal))
        {
            return headerVal.ToString();
        }

        var auth = request.Headers.Authorization.ToString();
        if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return auth["Bearer ".Length..].Trim();
        }

        return null;
    }
}
