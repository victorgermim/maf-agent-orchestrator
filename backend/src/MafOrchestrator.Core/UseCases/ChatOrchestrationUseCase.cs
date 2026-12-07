using System.Runtime.CompilerServices;
using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public sealed class ChatOrchestrationUseCase(
    IOrchestratorStore store,
    IWorkflowUseCase workflowUseCase,
    IAgentWorkflowExecutor executor,
    ISessionLockManager lockManager) : IChatOrchestrationUseCase
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async IAsyncEnumerable<ExecutionStreamEvent> RunSandboxStreamAsync(
        Guid workflowId,
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            throw new DomainValidationException("Message cannot be empty.");
        }

        var wf = await store.GetWorkflowAsync(workflowId, ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowId}' not found.");

        WorkflowExecutionSnapshot snapshot;
        int? releaseVersion = null;

        if (request.UseLiveRelease)
        {
            (snapshot, releaseVersion) = await LoadLiveSnapshotAsync(wf, ct);
        }
        else if (request.OverrideConfig is not null)
        {
            var tempWf = new WorkflowDefinition
            {
                Id = wf.Id,
                Name = request.OverrideConfig.Name.Trim(),
                Slug = request.OverrideConfig.Slug.Trim().ToLowerInvariant(),
                Description = request.OverrideConfig.Description.Trim(),
                Mode = request.OverrideConfig.Mode,
                EntryAgentKey = request.OverrideConfig.EntryAgentKey.Trim(),
                DefaultProviderId = request.OverrideConfig.DefaultProviderId,
                DefaultModel = string.IsNullOrWhiteSpace(request.OverrideConfig.DefaultModel) ? null : request.OverrideConfig.DefaultModel.Trim(),
                MaxHandoffs = request.OverrideConfig.MaxHandoffs,
                Agents = request.OverrideConfig.Agents,
                HandoffRoutes = request.OverrideConfig.HandoffRoutes ?? []
            };
            WorkflowValidator.Validate(tempWf);
            snapshot = await workflowUseCase.BuildExecutionSnapshotAsync(tempWf, ct);
        }
        else
        {
            WorkflowValidator.Validate(wf);
            snapshot = await workflowUseCase.BuildExecutionSnapshotAsync(wf, ct);
        }

        await foreach (var ev in ExecuteAndPersistAsync(wf, snapshot, releaseVersion, request, ct))
        {
            yield return ev;
        }
    }

    public async IAsyncEnumerable<ExecutionStreamEvent> RunLiveStreamAsync(
        string workflowSlug,
        string? providedApiKey,
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            throw new DomainValidationException("Message cannot be empty.");
        }

        var wf = await store.GetWorkflowBySlugAsync(workflowSlug.Trim().ToLowerInvariant(), ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowSlug}' not found.");

        if (!WorkflowUseCase.VerifyApiKey(wf, providedApiKey))
        {
            throw new UnauthorizedAccessException("Invalid or missing workflow API key.");
        }

        var (snapshot, releaseVersion) = await LoadLiveSnapshotAsync(wf, ct);

        await foreach (var ev in ExecuteAndPersistAsync(wf, snapshot, releaseVersion, request, ct))
        {
            yield return ev;
        }
    }

    public async Task<ChatResponse> RunSandboxAsync(Guid workflowId, ChatRequest request, CancellationToken ct = default)
        => await CollectResponseAsync(RunSandboxStreamAsync(workflowId, request, ct), ct);

    public async Task<ChatResponse> RunLiveAsync(string workflowSlug, string? providedApiKey, ChatRequest request, CancellationToken ct = default)
        => await CollectResponseAsync(RunLiveStreamAsync(workflowSlug, providedApiKey, request, ct), ct);

    public async Task<List<ConversationSessionDto>> ListSessionsAsync(Guid workflowId, CancellationToken ct = default)
    {
        var sessions = await store.GetSessionsAsync(workflowId, ct);
        return sessions.Select(s => new ConversationSessionDto(
            s.Id,
            s.WorkflowId,
            s.ReleaseVersion,
            s.Title,
            s.CreatedAtUtc,
            s.UpdatedAtUtc,
            s.Messages.OrderBy(m => m.CreatedAtUtc).Select(m => new ConversationMessageDto(
                m.Id, m.Role, m.Content, m.AgentKey, m.AgentName, m.MetadataJson, m.CreatedAtUtc)).ToList()
        )).ToList();
    }

    public async Task<bool> DeleteSessionAsync(Guid workflowId, Guid sessionId, CancellationToken ct = default)
        => await store.DeleteSessionAsync(workflowId, sessionId, ct);

    private async Task<(WorkflowExecutionSnapshot Snapshot, int VersionNumber)> LoadLiveSnapshotAsync(
        WorkflowDefinition wf,
        CancellationToken ct)
    {
        if (!wf.LiveReleaseId.HasValue)
        {
            throw new InvalidOperationException($"Workflow '{wf.Slug}' does not have an active live release yet.");
        }

        var release = await store.GetReleaseAsync(wf.Id, wf.LiveReleaseId.Value, ct)
            ?? throw new InvalidOperationException($"Live release '{wf.LiveReleaseId.Value}' could not be found.");

        var snapshot = JsonSerializer.Deserialize<WorkflowExecutionSnapshot>(release.SnapshotJson, JsonOpts)
            ?? throw new InvalidOperationException("Live release snapshot could not be deserialized.");

        return (snapshot, release.VersionNumber);
    }

    private async IAsyncEnumerable<ExecutionStreamEvent> ExecuteAndPersistAsync(
        WorkflowDefinition wf,
        WorkflowExecutionSnapshot snapshot,
        int? releaseVersion,
        ChatRequest request,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var extSession = string.IsNullOrWhiteSpace(request.ExternalSessionId) ? null : request.ExternalSessionId.Trim();
        var extMessage = string.IsNullOrWhiteSpace(request.ExternalMessageId) ? null : request.ExternalMessageId.Trim();
        var lockKey = $"{wf.Id:N}:{(request.SessionId?.ToString("N") ?? extSession ?? "ephemeral")}";

        await using var _ = await lockManager.AcquireAsync(lockKey, ct);

        var now = DateTimeOffset.UtcNow;
        ConversationSession session;
        if (request.SessionId.HasValue)
        {
            session = await store.GetSessionAsync(request.SessionId.Value, ct)
                ?? new ConversationSession
                {
                    Id = request.SessionId.Value,
                    WorkflowId = wf.Id,
                    ExternalSessionId = extSession,
                    ReleaseVersion = releaseVersion,
                    Title = BuildSessionTitle(request.Message),
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
        }
        else if (extSession is not null)
        {
            session = await store.GetSessionByExternalIdAsync(wf.Id, extSession, ct)
                ?? new ConversationSession
                {
                    Id = Guid.NewGuid(),
                    WorkflowId = wf.Id,
                    ExternalSessionId = extSession,
                    ReleaseVersion = releaseVersion,
                    Title = BuildSessionTitle(request.Message),
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
        }
        else
        {
            session = new ConversationSession
            {
                Id = Guid.NewGuid(),
                WorkflowId = wf.Id,
                ReleaseVersion = releaseVersion,
                Title = BuildSessionTitle(request.Message),
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
        }

        if (extMessage is not null && await store.HasExternalMessageAsync(session.Id, extMessage, ct))
        {
            var existingReply = await store.FindAssistantReplyForExternalMessageAsync(session.Id, extMessage, ct);
            yield return new ExecutionStreamEvent(
                Type: "run_started",
                SessionId: session.Id,
                WorkflowSlug: snapshot.Slug,
                Mode: snapshot.Mode.ToString(),
                ReleaseVersion: releaseVersion);

            yield return new ExecutionStreamEvent(
                Type: "done",
                SessionId: session.Id,
                WorkflowSlug: snapshot.Slug,
                Mode: snapshot.Mode.ToString(),
                ReleaseVersion: releaseVersion,
                FinalAgentKey: existingReply?.AgentKey ?? snapshot.EntryAgentKey,
                FinalAgentName: existingReply?.AgentName ?? string.Empty,
                Text: existingReply?.Content ?? string.Empty,
                TotalInputTokens: 0,
                TotalOutputTokens: 0,
                DurationMs: 0,
                AgentUsage: [],
                ToolCalls: [],
                Handoffs: [],
                Deduplicated: true);
            yield break;
        }

        var historySnapshot = session.Messages.OrderBy(m => m.CreatedAtUtc).ToList();
        await store.SaveSessionAsync(session, ct);

        var userMessage = new ConversationMessage
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            Role = MessageRole.User,
            Content = request.Message.Trim(),
            ExternalMessageId = extMessage,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await store.AddMessageAsync(userMessage, ct);

        var providers = await store.GetProvidersAsync(ct);
        var providersById = providers.ToDictionary(p => p.Id);
        var fallbackProvider = providers.FirstOrDefault(p => p.IsDefault) ?? providers.FirstOrDefault();

        var plan = new ResolvedWorkflowPlan(
            snapshot,
            providersById,
            fallbackProvider,
            historySnapshot,
            userMessage.Content,
            session.Id,
            releaseVersion,
            request.Context);

        ExecutionStreamEvent? doneEvent = null;
        ExecutionStreamEvent? errorEvent = null;

        await foreach (var ev in executor.ExecuteStreamAsync(plan, ct))
        {
            if (ev.Type == "done")
            {
                doneEvent = ev;
            }
            else if (ev.Type == "error")
            {
                errorEvent = ev;
            }

            yield return ev;
        }

        if (doneEvent is not null && errorEvent is null)
        {
            var metadata = JsonSerializer.Serialize(new
            {
                doneEvent.TotalInputTokens,
                doneEvent.TotalOutputTokens,
                doneEvent.DurationMs,
                doneEvent.AgentUsage,
                doneEvent.ToolCalls,
                doneEvent.Handoffs
            }, JsonOpts);

            await store.AddMessageAsync(new ConversationMessage
            {
                Id = Guid.NewGuid(),
                SessionId = session.Id,
                Role = MessageRole.Assistant,
                Content = doneEvent.Text ?? string.Empty,
                ExternalMessageId = extMessage,
                AgentKey = doneEvent.FinalAgentKey,
                AgentName = doneEvent.FinalAgentName,
                MetadataJson = metadata,
                CreatedAtUtc = DateTimeOffset.UtcNow
            }, ct);
        }
    }

    private static async Task<ChatResponse> CollectResponseAsync(
        IAsyncEnumerable<ExecutionStreamEvent> stream,
        CancellationToken ct)
    {
        ExecutionStreamEvent? done = null;
        ExecutionStreamEvent? err = null;

        await foreach (var ev in stream.WithCancellation(ct))
        {
            if (ev.Type == "done")
            {
                done = ev;
            }
            else if (ev.Type == "error")
            {
                err = ev;
            }
        }

        if (err is not null)
        {
            throw new InvalidOperationException(err.Message ?? "Workflow execution failed.");
        }

        if (done is null)
        {
            throw new InvalidOperationException("Workflow execution completed without a final result.");
        }

        return new ChatResponse(
            done.SessionId ?? Guid.Empty,
            done.WorkflowSlug ?? string.Empty,
            done.Mode ?? string.Empty,
            done.ReleaseVersion,
            done.FinalAgentKey ?? string.Empty,
            done.FinalAgentName ?? string.Empty,
            done.Text ?? string.Empty,
            done.TotalInputTokens ?? 0,
            done.TotalOutputTokens ?? 0,
            done.DurationMs ?? 0,
            done.AgentUsage ?? [],
            done.ToolCalls ?? [],
            done.Handoffs ?? [],
            done.Deduplicated ?? false);
    }

    private static string BuildSessionTitle(string message)
    {
        var trimmed = message.Trim();
        return trimmed.Length <= 60 ? trimmed : trimmed[..57] + "...";
    }
}
