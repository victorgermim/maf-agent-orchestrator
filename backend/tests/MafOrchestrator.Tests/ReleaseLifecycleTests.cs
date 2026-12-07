using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.UseCases;
using MafOrchestrator.Server.Adapters.Outbound.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MafOrchestrator.Tests;

public sealed class ReleaseLifecycleTests
{
    [Fact]
    public async Task Releases_Are_Immutable_Support_Rollback_And_Verify_ApiKeys()
    {
        var ct = TestContext.Current.CancellationToken;
        var dbOpts = new DbContextOptionsBuilder<OrchestratorDbContext>()
            .UseInMemoryDatabase($"release-test-{Guid.NewGuid()}")
            .Options;
        await using var db = new OrchestratorDbContext(dbOpts);
        var store = new PostgresOrchestratorStore(db);
        var svc = new WorkflowUseCase(store);

        var created = await svc.CreateAsync(new UpsertWorkflowRequest(
            "Support Bot",
            "support-bot",
            "Initial",
            OrchestrationMode.Single,
            "main",
            null,
            null,
            4,
            [new AgentDefinition { Key = "main", Name = "Main", SystemPrompt = "Prompt v1" }],
            []), ct);

        var r1 = await svc.CreateReleaseAsync(created.Id, new CreateReleaseRequest("First release"), ct);
        Assert.Equal(1, r1.VersionNumber);
        Assert.True(r1.IsLive);

        await svc.UpdateAsync(created.Id, new UpsertWorkflowRequest(
            "Support Bot",
            "support-bot",
            "Updated",
            OrchestrationMode.Single,
            "main",
            null,
            null,
            4,
            [new AgentDefinition { Key = "main", Name = "Main", SystemPrompt = "Prompt v2" }],
            []), ct);

        var r2 = await svc.CreateReleaseAsync(created.Id, new CreateReleaseRequest("Second release"), ct);
        Assert.Equal(2, r2.VersionNumber);
        Assert.False(r2.IsLive);

        await svc.ActivateReleaseAsync(created.Id, r2.Id, ct);
        var afterPromote = await svc.GetAsync(created.Id, ct);
        Assert.Equal(2, afterPromote.LiveVersionNumber);

        await svc.ActivateReleaseAsync(created.Id, r1.Id, ct);
        var afterRollback = await svc.GetAsync(created.Id, ct);
        Assert.Equal(1, afterRollback.LiveVersionNumber);

        var releases = await svc.ListReleasesAsync(created.Id, ct);
        Assert.Contains("Prompt v1", releases.Single(r => r.VersionNumber == 1).SnapshotJson);
        Assert.Contains("Prompt v2", releases.Single(r => r.VersionNumber == 2).SnapshotJson);

        var key = await svc.GenerateApiKeyAsync(created.Id, ct);
        var wfEntity = await store.GetWorkflowAsync(created.Id, ct);
        Assert.True(WorkflowUseCase.VerifyApiKey(wfEntity!, key.ApiKey));
        Assert.False(WorkflowUseCase.VerifyApiKey(wfEntity!, "wrong-key"));

        await svc.RevokeApiKeyAsync(created.Id, ct);
        wfEntity = await store.GetWorkflowAsync(created.Id, ct);
        Assert.True(WorkflowUseCase.VerifyApiKey(wfEntity!, null));
    }
}
