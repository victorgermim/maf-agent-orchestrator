using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;

namespace MafOrchestrator.Core.Ports.Contracts;

public sealed record AuthConfigPayload(
    string? BearerToken,
    string? ApiKeyName,
    string? ApiKeyValue,
    string? Username,
    string? Password,
    List<KeyValueEntry>? CustomHeaders
);

public sealed record LlmProviderDto(
    Guid Id,
    string Name,
    LlmProviderType ProviderType,
    string? BaseUrl,
    string DefaultModel,
    string? ApiKeyMask,
    bool HasApiKey,
    bool IsDefault,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc
);

public sealed record UpsertLlmProviderRequest(
    string Name,
    LlmProviderType ProviderType,
    string? BaseUrl,
    string DefaultModel,
    string? ApiKey,
    bool ClearApiKey,
    bool IsDefault
);

public sealed record LlmConnectionTestResult(
    bool Success,
    long LatencyMs,
    string? ModelResponded,
    string? Preview,
    string? Error
);

public sealed record HttpToolDto(
    Guid Id,
    string Name,
    string DisplayName,
    string Description,
    HttpToolMethod Method,
    string UrlTemplate,
    List<ToolParameterDefinition> Parameters,
    List<KeyValueEntry> QueryParams,
    List<KeyValueEntry> Headers,
    string? BodyTemplate,
    ToolAuthType AuthType,
    string? AuthMask,
    bool HasAuthSecret,
    int TimeoutSeconds,
    int MaxResponseBytes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc
);

public sealed record UpsertHttpToolRequest(
    string Name,
    string DisplayName,
    string Description,
    HttpToolMethod Method,
    string UrlTemplate,
    List<ToolParameterDefinition>? Parameters,
    List<KeyValueEntry>? QueryParams,
    List<KeyValueEntry>? Headers,
    string? BodyTemplate,
    ToolAuthType AuthType,
    AuthConfigPayload? AuthConfig,
    bool ClearAuthSecret,
    int TimeoutSeconds = 30,
    int MaxResponseBytes = 131072
);

public sealed record TestHttpToolRequest(
    Dictionary<string, object?>? Arguments,
    UpsertHttpToolRequest? InlineTool
);

public sealed record HttpToolExecutionResult(
    bool Success,
    int? StatusCode,
    long DurationMs,
    string? ContentType,
    string Body,
    bool Truncated,
    string? Error
);

public sealed record McpServerDto(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    string EndpointUrl,
    ToolAuthType AuthType,
    string? AuthMask,
    bool HasAuthSecret,
    List<McpToolDescriptor> DiscoveredTools,
    DateTimeOffset? LastDiscoveredAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc
);

public sealed record UpsertMcpServerRequest(
    string Name,
    string Slug,
    string Description,
    string EndpointUrl,
    ToolAuthType AuthType,
    AuthConfigPayload? AuthConfig,
    bool ClearAuthSecret,
    List<McpToolDescriptor>? DiscoveredTools
);

public sealed record DiscoverMcpInlineRequest(
    string EndpointUrl,
    ToolAuthType AuthType,
    AuthConfigPayload? AuthConfig,
    Guid? ExistingServerId
);

public sealed record McpDiscoveryResult(
    bool Success,
    List<McpToolDescriptor> Tools,
    string? Error
);

public sealed record BuiltInToolDescriptor(
    string Name,
    string DisplayName,
    string Description,
    string ParametersSchemaJson
);
