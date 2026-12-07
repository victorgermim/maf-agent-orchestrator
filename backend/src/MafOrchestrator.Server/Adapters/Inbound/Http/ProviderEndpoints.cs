using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;

namespace MafOrchestrator.Server.Adapters.Inbound.Http;

public static class ProviderEndpoints
{
    public static void MapProviderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/providers").WithTags("LLM Providers");

        group.MapGet("/", async (IProviderUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.ListAsync(ct)));

        group.MapPost("/", async (UpsertLlmProviderRequest req, IProviderUseCase useCase, CancellationToken ct) =>
        {
            var created = await useCase.CreateAsync(req, ct);
            return Results.Created($"/api/providers/{created.Id}", created);
        });

        group.MapPut("/{id:guid}", async (Guid id, UpsertLlmProviderRequest req, IProviderUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.UpdateAsync(id, req, ct)));

        group.MapDelete("/{id:guid}", async (Guid id, IProviderUseCase useCase, CancellationToken ct)
            => await useCase.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        group.MapPost("/{id:guid}/test", async (Guid id, IProviderUseCase useCase, CancellationToken ct)
            => Results.Ok(await useCase.TestAsync(id, ct)));
    }
}
