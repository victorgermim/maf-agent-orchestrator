namespace MafOrchestrator.Core.Domain.Models;

public sealed class ChatwootChannelConfig
{
    public string BaseUrl { get; set; } = string.Empty;
    public int? AccountId { get; set; }
    public bool IgnoreNonIncoming { get; set; } = true;
    public List<string> OnlyWhenStatuses { get; set; } = [];
    public bool SendPrivateNoteOnError { get; set; }
}

public sealed class GenericWebhookChannelConfig
{
    public string MessagePath { get; set; } = "message";
    public string SessionIdPath { get; set; } = "sessionId";
    public string? MessageIdPath { get; set; }
    public string? EventFilterPath { get; set; }
    public string? EventFilterValue { get; set; }
    public List<KeyValueEntry> ContextMappings { get; set; } = [];
    public string? ReplyUrlTemplate { get; set; }
    public HttpToolMethod ReplyMethod { get; set; } = HttpToolMethod.POST;
    public List<KeyValueEntry> ReplyHeaders { get; set; } = [];
    public string? ReplyBodyTemplate { get; set; }
}

public sealed class ChannelConnection
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ChannelType ChannelType { get; set; } = ChannelType.Chatwoot;
    public Guid WorkflowId { get; set; }
    public bool UseWorkingDraft { get; set; }
    public bool Enabled { get; set; } = true;
    public bool AsyncProcessing { get; set; } = true;
    public string? EncryptedInboundSecret { get; set; }
    public string? InboundSecretMask { get; set; }
    public ToolAuthType AuthType { get; set; } = ToolAuthType.None;
    public string? EncryptedAuthConfig { get; set; }
    public string? AuthMask { get; set; }
    public ChatwootChannelConfig ChatwootConfig { get; set; } = new();
    public GenericWebhookChannelConfig GenericConfig { get; set; } = new();
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
