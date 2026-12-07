using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;

namespace MafOrchestrator.Core.Ports.Contracts;

public sealed record WorkflowSummaryDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    OrchestrationMode Mode,
    int AgentCount,
    int? LiveVersionNumber,
    bool HasApiKey,
    string? ApiKeyPrefix,
    DateTimeOffset UpdatedAtUtc
);

public sealed record WorkflowDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    OrchestrationMode Mode,
    string EntryAgentKey,
    Guid? DefaultProviderId,
    string? DefaultModel,
    int MaxHandoffs,
    bool HasApiKey,
    string? ApiKeyPrefix,
    List<AgentDefinition> Agents,
    List<HandoffRouteDefinition> HandoffRoutes,
    Guid? LiveReleaseId,
    int? LiveVersionNumber,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc
);

public sealed record UpsertWorkflowRequest(
    string Name,
    string Slug,
    string Description,
    OrchestrationMode Mode,
    string EntryAgentKey,
    Guid? DefaultProviderId,
    string? DefaultModel,
    int MaxHandoffs,
    List<AgentDefinition> Agents,
    List<HandoffRouteDefinition>? HandoffRoutes
);

public sealed record CreateReleaseRequest(string? Notes);

public sealed record WorkflowReleaseDto(
    Guid Id,
    Guid WorkflowId,
    int VersionNumber,
    string Notes,
    string SnapshotJson,
    bool IsLive,
    DateTimeOffset CreatedAtUtc
);

public sealed record GeneratedApiKeyDto(
    string ApiKey,
    string Prefix
);

public sealed record WorkflowExecutionSnapshot(
    Guid WorkflowId,
    string Name,
    string Slug,
    OrchestrationMode Mode,
    string EntryAgentKey,
    Guid? DefaultProviderId,
    string? DefaultModel,
    int MaxHandoffs,
    List<AgentDefinition> Agents,
    List<HandoffRouteDefinition> HandoffRoutes,
    List<HttpToolDefinition> HttpTools,
    List<McpServerDefinition> McpServers
);

public sealed record ChatRequest(
    Guid? SessionId,
    string Message,
    UpsertWorkflowRequest? OverrideConfig = null,
    bool UseLiveRelease = false,
    string? ExternalSessionId = null,
    string? ExternalMessageId = null,
    Dictionary<string, string>? Context = null
);

public sealed record AgentUsageSummary(
    string AgentKey,
    string AgentName,
    long InputTokens,
    long OutputTokens,
    long TotalTokens
);

public sealed record ToolTraceItem(
    string CallId,
    string AgentKey,
    string ToolName,
    string Source,
    string ArgumentsJson,
    bool Success,
    long DurationMs,
    string ResultPreview
);

public sealed record HandoffTraceItem(
    string FromAgentKey,
    string ToAgentKey,
    string? Reason
);

public sealed record ExecutionStreamEvent(
    string Type,
    Guid? SessionId = null,
    string? WorkflowSlug = null,
    string? Mode = null,
    int? ReleaseVersion = null,
    string? AgentKey = null,
    string? AgentName = null,
    string? FromAgentKey = null,
    string? ToAgentKey = null,
    string? Reason = null,
    string? Text = null,
    string? CallId = null,
    string? ToolName = null,
    string? Source = null,
    string? ArgumentsJson = null,
    bool? Success = null,
    long? DurationMs = null,
    string? ResultPreview = null,
    long? InputTokens = null,
    long? OutputTokens = null,
    long? TotalTokens = null,
    string? FinalAgentKey = null,
    string? FinalAgentName = null,
    long? TotalInputTokens = null,
    long? TotalOutputTokens = null,
    List<AgentUsageSummary>? AgentUsage = null,
    List<ToolTraceItem>? ToolCalls = null,
    List<HandoffTraceItem>? Handoffs = null,
    string? Code = null,
    string? Message = null,
    bool? Deduplicated = null
);

public sealed record ChatResponse(
    Guid SessionId,
    string WorkflowSlug,
    string Mode,
    int? ReleaseVersion,
    string FinalAgentKey,
    string FinalAgentName,
    string Text,
    long TotalInputTokens,
    long TotalOutputTokens,
    long DurationMs,
    List<AgentUsageSummary> AgentUsage,
    List<ToolTraceItem> ToolCalls,
    List<HandoffTraceItem> Handoffs,
    bool Deduplicated = false
);

public sealed record ConversationSessionDto(
    Guid Id,
    Guid WorkflowId,
    int? ReleaseVersion,
    string Title,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    List<ConversationMessageDto> Messages
);

public sealed record ConversationMessageDto(
    Guid Id,
    MessageRole Role,
    string Content,
    string? AgentKey,
    string? AgentName,
    string? MetadataJson,
    DateTimeOffset CreatedAtUtc
);

public sealed record ResolvedWorkflowPlan(
    WorkflowExecutionSnapshot Snapshot,
    IReadOnlyDictionary<Guid, LlmProviderProfile> ProvidersById,
    LlmProviderProfile? FallbackProvider,
    IReadOnlyList<ConversationMessage> History,
    string UserMessage,
    Guid SessionId,
    int? ReleaseVersion,
    IReadOnlyDictionary<string, string>? Context = null
);
