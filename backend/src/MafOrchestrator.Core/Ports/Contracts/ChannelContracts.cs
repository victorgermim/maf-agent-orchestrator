using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;

namespace MafOrchestrator.Core.Ports.Contracts;

public sealed record ChannelDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    ChannelType ChannelType,
    Guid WorkflowId,
    bool UseWorkingDraft,
    bool Enabled,
    bool AsyncProcessing,
    string? InboundSecretMask,
    bool HasInboundSecret,
    ToolAuthType AuthType,
    string? AuthMask,
    bool HasAuthSecret,
    ChatwootChannelConfig ChatwootConfig,
    GenericWebhookChannelConfig GenericConfig,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc
);

public sealed record UpsertChannelRequest(
    string Name,
    string Slug,
    string Description,
    ChannelType ChannelType,
    Guid WorkflowId,
    bool UseWorkingDraft,
    bool Enabled,
    bool AsyncProcessing,
    string? InboundSecret,
    bool ClearInboundSecret,
    ToolAuthType AuthType,
    AuthConfigPayload? AuthConfig,
    bool ClearAuthSecret,
    ChatwootChannelConfig? ChatwootConfig,
    GenericWebhookChannelConfig? GenericConfig
);

public sealed record ChannelReplyPayload(
    string Text,
    Guid SessionId,
    string ExternalSessionId,
    string? AgentName,
    Dictionary<string, string> Context,
    bool IsErrorNote = false
);

public sealed record WebhookHandleResult(
    string Status,
    string? Reason,
    Guid? SessionId,
    string? ExternalSessionId,
    string? ExternalMessageId,
    string? ReplyText,
    string? AgentName,
    bool ReplyDispatched
);

public sealed record SimulateChannelRequest(
    string PayloadJson,
    bool SendOutboundReply = false
);

public sealed record BackgroundChannelJob(
    Guid ChannelId,
    Guid WorkflowId,
    bool UseWorkingDraft,
    ChatRequest ChatRequest,
    ChannelReplyPayload BaseReplyMeta
);
