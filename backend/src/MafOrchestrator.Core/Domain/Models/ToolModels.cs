namespace MafOrchestrator.Core.Domain.Models;

public sealed class LlmProviderProfile
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public LlmProviderType ProviderType { get; set; } = LlmProviderType.OpenAI;
    public string? BaseUrl { get; set; }
    public string DefaultModel { get; set; } = "gpt-4o-mini";
    public string? EncryptedApiKey { get; set; }
    public string? ApiKeyMask { get; set; }
    public bool IsDefault { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class KeyValueEntry
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class ToolParameterDefinition
{
    public string Name { get; set; } = string.Empty;
    public ParameterValueType Type { get; set; } = ParameterValueType.String;
    public string Description { get; set; } = string.Empty;
    public bool Required { get; set; } = true;
    public string? DefaultValue { get; set; }
    public List<string> EnumValues { get; set; } = [];
}

public sealed class HttpToolDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public HttpToolMethod Method { get; set; } = HttpToolMethod.GET;
    public string UrlTemplate { get; set; } = string.Empty;
    public List<ToolParameterDefinition> Parameters { get; set; } = [];
    public List<KeyValueEntry> QueryParams { get; set; } = [];
    public List<KeyValueEntry> Headers { get; set; } = [];
    public string? BodyTemplate { get; set; }
    public ToolAuthType AuthType { get; set; } = ToolAuthType.None;
    public string? EncryptedAuthConfig { get; set; }
    public string? AuthMask { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
    public int MaxResponseBytes { get; set; } = 131072;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class McpToolDescriptor
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InputSchemaJson { get; set; } = "{}";
    public bool Enabled { get; set; } = true;
}

public sealed class McpServerDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string EndpointUrl { get; set; } = string.Empty;
    public ToolAuthType AuthType { get; set; } = ToolAuthType.None;
    public string? EncryptedAuthConfig { get; set; }
    public string? AuthMask { get; set; }
    public List<McpToolDescriptor> DiscoveredTools { get; set; } = [];
    public DateTimeOffset? LastDiscoveredAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
