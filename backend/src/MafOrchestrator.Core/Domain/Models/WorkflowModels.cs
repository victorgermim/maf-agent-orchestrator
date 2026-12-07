namespace MafOrchestrator.Core.Domain.Models;

public sealed class McpToolReference
{
    public Guid ServerId { get; set; }
    public string ToolName { get; set; } = string.Empty;
}

public sealed class AgentDefinition
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SystemPrompt { get; set; } = string.Empty;
    public int Order { get; set; }
    public Guid? ProviderId { get; set; }
    public string? ModelOverride { get; set; }
    public float? Temperature { get; set; }
    public float? TopP { get; set; }
    public int? MaxTokens { get; set; }
    public List<Guid> HttpToolIds { get; set; } = [];
    public List<McpToolReference> McpToolRefs { get; set; } = [];
    public List<string> BuiltInToolNames { get; set; } = [];
    public double? PositionX { get; set; }
    public double? PositionY { get; set; }
}

public sealed class HandoffRouteDefinition
{
    public string FromAgentKey { get; set; } = string.Empty;
    public string ToAgentKey { get; set; } = string.Empty;
    public string? Reason { get; set; }
}

public sealed class WorkflowDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public OrchestrationMode Mode { get; set; } = OrchestrationMode.Single;
    public string EntryAgentKey { get; set; } = string.Empty;
    public Guid? DefaultProviderId { get; set; }
    public string? DefaultModel { get; set; }
    public int MaxHandoffs { get; set; } = 6;
    public string? ApiKeyHash { get; set; }
    public string? ApiKeyPrefix { get; set; }
    public List<AgentDefinition> Agents { get; set; } = [];
    public List<HandoffRouteDefinition> HandoffRoutes { get; set; } = [];
    public Guid? LiveReleaseId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class WorkflowRelease
{
    public Guid Id { get; set; }
    public Guid WorkflowId { get; set; }
    public int VersionNumber { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string SnapshotJson { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class ConversationSession
{
    public Guid Id { get; set; }
    public Guid WorkflowId { get; set; }
    public string? ExternalSessionId { get; set; }
    public int? ReleaseVersion { get; set; }
    public string Title { get; set; } = string.Empty;
    public List<ConversationMessage> Messages { get; set; } = [];
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class ConversationMessage
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public MessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? ExternalMessageId { get; set; }
    public string? AgentKey { get; set; }
    public string? AgentName { get; set; }
    public string? MetadataJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
