using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public sealed class McpServerUseCase(
    IOrchestratorStore store,
    ISecretProtector protector,
    IMcpClientService mcpClient) : IMcpServerUseCase
{
    public async Task<List<McpServerDto>> ListAsync(CancellationToken ct = default)
    {
        var servers = await store.GetMcpServersAsync(ct);
        return servers.Select(ToDto).ToList();
    }

    public async Task<McpServerDto> CreateAsync(UpsertMcpServerRequest req, CancellationToken ct = default)
    {
        var existing = await store.GetMcpServersAsync(ct);
        if (existing.Any(s => string.Equals(s.Slug, req.Slug.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"An MCP server with slug '{req.Slug.Trim()}' already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var server = new McpServerDefinition
        {
            Id = Guid.NewGuid(),
            Name = req.Name.Trim(),
            Slug = req.Slug.Trim().ToLowerInvariant(),
            Description = req.Description.Trim(),
            EndpointUrl = req.EndpointUrl.Trim(),
            AuthType = req.AuthType,
            DiscoveredTools = req.DiscoveredTools ?? [],
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var (encrypted, mask) = AuthConfigHelper.Protect(protector, req.AuthType, req.AuthConfig);
        server.EncryptedAuthConfig = encrypted;
        server.AuthMask = mask;

        ToolValidator.ValidateMcpServer(server);
        await store.SaveMcpServerAsync(server, ct);
        return ToDto(server);
    }

    public async Task<McpServerDto> UpdateAsync(Guid id, UpsertMcpServerRequest req, CancellationToken ct = default)
    {
        var server = await store.GetMcpServerAsync(id, ct)
            ?? throw new KeyNotFoundException($"MCP server '{id}' not found.");

        var existing = await store.GetMcpServersAsync(ct);
        if (existing.Any(s => s.Id != id && string.Equals(s.Slug, req.Slug.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"Another MCP server with slug '{req.Slug.Trim()}' already exists.");
        }

        server.Name = req.Name.Trim();
        server.Slug = req.Slug.Trim().ToLowerInvariant();
        server.Description = req.Description.Trim();
        server.EndpointUrl = req.EndpointUrl.Trim();
        server.AuthType = req.AuthType;
        if (req.DiscoveredTools is not null)
        {
            server.DiscoveredTools = req.DiscoveredTools;
        }
        server.UpdatedAtUtc = DateTimeOffset.UtcNow;

        if (req.AuthType == ToolAuthType.None || req.ClearAuthSecret)
        {
            server.EncryptedAuthConfig = null;
            server.AuthMask = null;
        }
        else if (AuthConfigHelper.HasAnySecretValue(req.AuthConfig))
        {
            var (encrypted, mask) = AuthConfigHelper.Protect(protector, req.AuthType, req.AuthConfig);
            server.EncryptedAuthConfig = encrypted;
            server.AuthMask = mask;
        }

        ToolValidator.ValidateMcpServer(server);
        await store.SaveMcpServerAsync(server, ct);
        return ToDto(server);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await store.DeleteMcpServerAsync(id, ct);

    public async Task<McpServerDto> DiscoverAndSaveAsync(Guid id, CancellationToken ct = default)
    {
        var server = await store.GetMcpServerAsync(id, ct)
            ?? throw new KeyNotFoundException($"MCP server '{id}' not found.");

        var auth = AuthConfigHelper.Unprotect(protector, server.EncryptedAuthConfig);
        var result = await mcpClient.DiscoverToolsAsync(server.EndpointUrl, server.AuthType, auth, ct);
        if (!result.Success)
        {
            throw new InvalidOperationException(result.Error ?? "Failed to discover tools from MCP server.");
        }

        var previouslyDisabled = server.DiscoveredTools
            .Where(t => !t.Enabled)
            .Select(t => t.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var tool in result.Tools)
        {
            if (previouslyDisabled.Contains(tool.Name))
            {
                tool.Enabled = false;
            }
        }

        server.DiscoveredTools = result.Tools;
        server.LastDiscoveredAtUtc = DateTimeOffset.UtcNow;
        server.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await store.SaveMcpServerAsync(server, ct);
        return ToDto(server);
    }

    public async Task<McpDiscoveryResult> DiscoverInlineAsync(DiscoverMcpInlineRequest req, CancellationToken ct = default)
    {
        if (!ToolValidator.TryValidateAbsoluteHttpUrl(req.EndpointUrl, out var urlError))
        {
            throw new DomainValidationException(urlError!);
        }

        var auth = req.AuthConfig;
        if (!AuthConfigHelper.HasAnySecretValue(auth) && req.ExistingServerId.HasValue)
        {
            var existing = await store.GetMcpServerAsync(req.ExistingServerId.Value, ct);
            if (existing is not null && existing.AuthType == req.AuthType)
            {
                auth = AuthConfigHelper.Unprotect(protector, existing.EncryptedAuthConfig);
            }
        }

        return await mcpClient.DiscoverToolsAsync(req.EndpointUrl.Trim(), req.AuthType, auth, ct);
    }

    private static McpServerDto ToDto(McpServerDefinition s) => new(
        s.Id,
        s.Name,
        s.Slug,
        s.Description,
        s.EndpointUrl,
        s.AuthType,
        s.AuthMask,
        !string.IsNullOrWhiteSpace(s.EncryptedAuthConfig),
        s.DiscoveredTools,
        s.LastDiscoveredAtUtc,
        s.CreatedAtUtc,
        s.UpdatedAtUtc);
}
