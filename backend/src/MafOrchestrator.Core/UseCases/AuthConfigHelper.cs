using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public static class AuthConfigHelper
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static (string? Encrypted, string? Mask) Protect(
        ISecretProtector protector,
        ToolAuthType authType,
        AuthConfigPayload? payload)
    {
        if (authType == ToolAuthType.None || payload is null)
        {
            return (null, null);
        }

        var json = JsonSerializer.Serialize(payload, JsonOpts);
        var encrypted = protector.Protect(json);
        var mask = authType switch
        {
            ToolAuthType.Bearer => !string.IsNullOrWhiteSpace(payload.BearerToken)
                ? $"Bearer {protector.Mask(payload.BearerToken)}"
                : null,
            ToolAuthType.ApiKeyHeader => !string.IsNullOrWhiteSpace(payload.ApiKeyValue)
                ? $"{payload.ApiKeyName ?? "X-API-Key"}: {protector.Mask(payload.ApiKeyValue)}"
                : null,
            ToolAuthType.ApiKeyQuery => !string.IsNullOrWhiteSpace(payload.ApiKeyValue)
                ? $"?{payload.ApiKeyName ?? "api_key"}={protector.Mask(payload.ApiKeyValue)}"
                : null,
            ToolAuthType.Basic => !string.IsNullOrWhiteSpace(payload.Username)
                ? $"Basic {payload.Username}:****"
                : null,
            ToolAuthType.CustomHeaders => payload.CustomHeaders is { Count: > 0 }
                ? $"{payload.CustomHeaders.Count} custom header(s)"
                : null,
            _ => null
        };

        return (encrypted, mask);
    }

    public static AuthConfigPayload? Unprotect(ISecretProtector protector, string? encrypted)
    {
        if (string.IsNullOrWhiteSpace(encrypted))
        {
            return null;
        }

        var json = protector.Unprotect(encrypted);
        return JsonSerializer.Deserialize<AuthConfigPayload>(json, JsonOpts);
    }

    public static bool HasAnySecretValue(AuthConfigPayload? payload)
    {
        if (payload is null)
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(payload.BearerToken)
            || !string.IsNullOrWhiteSpace(payload.ApiKeyValue)
            || !string.IsNullOrWhiteSpace(payload.Password)
            || !string.IsNullOrWhiteSpace(payload.Username)
            || (payload.CustomHeaders is { Count: > 0 });
    }
}
