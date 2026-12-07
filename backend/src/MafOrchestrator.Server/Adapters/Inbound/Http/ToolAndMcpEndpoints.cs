using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Server.Adapters.Inbound.Http;

public static class ToolAndMcpEndpoints
{
    public static void MapToolAndMcpEndpoints(this IEndpointRouteBuilder app)
    {
        var tools = app.MapGroup("/api/tools").WithTags("Tools & MCP");

        tools.MapGet("/builtins", (IBuiltInToolCatalog catalog)
            => Results.Ok(catalog.List()));

        // Custom HTTP Tools
        tools.MapGet("/http", async (IHttpToolUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.ListAsync(ct)));

        tools.MapPost("/http", async (UpsertHttpToolRequest req, IHttpToolUseCase useCase, CancellationToken ct) =>
        {
            var created = await useCase.CreateAsync(req, ct);
            return Results.Created($"/api/tools/http/{created.Id}", created);
        });

        tools.MapPut("/http/{id:guid}", async (Guid id, UpsertHttpToolRequest req, IHttpToolUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.UpdateAsync(id, req, ct)));

        tools.MapDelete("/http/{id:guid}", async (Guid id, IHttpToolUseCase useCase, CancellationToken ct)
            => await useCase.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        tools.MapPost("/http/{id:guid}/test", async (Guid id, TestHttpToolRequest req, IHttpToolUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.TestSavedAsync(id, req, ct)));

        tools.MapPost("/http/test-inline", async (TestHttpToolRequest req, IHttpToolUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.TestInlineAsync(req, ct)));

        // MCP Servers (Streamable HTTP)
        tools.MapGet("/mcp", async (IMcpServerUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.ListAsync(ct)));

        tools.MapPost("/mcp", async (UpsertMcpServerRequest req, IMcpServerUseCase useCase, CancellationToken ct) =>
        {
            var created = await useCase.CreateAsync(req, ct);
            return Results.Created($"/api/tools/mcp/{created.Id}", created);
        });

        tools.MapPut("/mcp/{id:guid}", async (Guid id, UpsertMcpServerRequest req, IMcpServerUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.UpdateAsync(id, req, ct)));

        tools.MapDelete("/mcp/{id:guid}", async (Guid id, IMcpServerUseCase useCase, CancellationToken ct)
            => await useCase.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        tools.MapPost("/mcp/{id:guid}/discover", async (Guid id, IMcpServerUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.DiscoverAndSaveAsync(id, ct)));

        tools.MapPost("/mcp/discover-inline", async (DiscoverMcpInlineRequest req, IMcpServerUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.DiscoverInlineAsync(req, ct)));
    }
}
