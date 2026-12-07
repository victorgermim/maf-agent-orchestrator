using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public sealed class HttpToolUseCase(
    IOrchestratorStore store,
    ISecretProtector protector,
    IHttpToolRunner runner) : IHttpToolUseCase
{
    public async Task<List<HttpToolDto>> ListAsync(CancellationToken ct = default)
    {
        var tools = await store.GetHttpToolsAsync(ct);
        return tools.Select(ToDto).ToList();
    }

    public async Task<HttpToolDto> CreateAsync(UpsertHttpToolRequest req, CancellationToken ct = default)
    {
        var existing = await store.GetHttpToolsAsync(ct);
        if (existing.Any(t => string.Equals(t.Name, req.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"An HTTP tool named '{req.Name.Trim()}' already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var tool = MapToEntity(new HttpToolDefinition { Id = Guid.NewGuid(), CreatedAtUtc = now }, req, now);

        var (encrypted, mask) = AuthConfigHelper.Protect(protector, req.AuthType, req.AuthConfig);
        tool.EncryptedAuthConfig = encrypted;
        tool.AuthMask = mask;

        ToolValidator.ValidateHttpTool(tool);
        await store.SaveHttpToolAsync(tool, ct);
        return ToDto(tool);
    }

    public async Task<HttpToolDto> UpdateAsync(Guid id, UpsertHttpToolRequest req, CancellationToken ct = default)
    {
        var tool = await store.GetHttpToolAsync(id, ct)
            ?? throw new KeyNotFoundException($"HTTP tool '{id}' not found.");

        var existing = await store.GetHttpToolsAsync(ct);
        if (existing.Any(t => t.Id != id && string.Equals(t.Name, req.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"Another HTTP tool named '{req.Name.Trim()}' already exists.");
        }

        MapToEntity(tool, req, DateTimeOffset.UtcNow);

        if (req.AuthType == ToolAuthType.None || req.ClearAuthSecret)
        {
            tool.EncryptedAuthConfig = null;
            tool.AuthMask = null;
        }
        else if (AuthConfigHelper.HasAnySecretValue(req.AuthConfig))
        {
            var (encrypted, mask) = AuthConfigHelper.Protect(protector, req.AuthType, req.AuthConfig);
            tool.EncryptedAuthConfig = encrypted;
            tool.AuthMask = mask;
        }

        ToolValidator.ValidateHttpTool(tool);
        await store.SaveHttpToolAsync(tool, ct);
        return ToDto(tool);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await store.DeleteHttpToolAsync(id, ct);

    public async Task<HttpToolExecutionResult> TestSavedAsync(Guid id, TestHttpToolRequest req, CancellationToken ct = default)
    {
        var tool = await store.GetHttpToolAsync(id, ct)
            ?? throw new KeyNotFoundException($"HTTP tool '{id}' not found.");

        var auth = AuthConfigHelper.Unprotect(protector, tool.EncryptedAuthConfig);
        return await runner.ExecuteAsync(tool, auth, req.Arguments ?? new Dictionary<string, object?>(), ct);
    }

    public async Task<HttpToolExecutionResult> TestInlineAsync(TestHttpToolRequest req, CancellationToken ct = default)
    {
        if (req.InlineTool is null)
        {
            throw new DomainValidationException("InlineTool definition is required.");
        }

        var now = DateTimeOffset.UtcNow;
        var tool = MapToEntity(new HttpToolDefinition { Id = Guid.NewGuid(), CreatedAtUtc = now }, req.InlineTool, now);
        ToolValidator.ValidateHttpTool(tool);

        return await runner.ExecuteAsync(tool, req.InlineTool.AuthConfig, req.Arguments ?? new Dictionary<string, object?>(), ct);
    }

    private static HttpToolDefinition MapToEntity(HttpToolDefinition target, UpsertHttpToolRequest req, DateTimeOffset now)
    {
        target.Name = req.Name.Trim();
        target.DisplayName = string.IsNullOrWhiteSpace(req.DisplayName) ? req.Name.Trim() : req.DisplayName.Trim();
        target.Description = req.Description.Trim();
        target.Method = req.Method;
        target.UrlTemplate = req.UrlTemplate.Trim();
        target.Parameters = req.Parameters ?? [];
        target.QueryParams = req.QueryParams ?? [];
        target.Headers = req.Headers ?? [];
        target.BodyTemplate = string.IsNullOrWhiteSpace(req.BodyTemplate) ? null : req.BodyTemplate;
        target.AuthType = req.AuthType;
        target.TimeoutSeconds = req.TimeoutSeconds;
        target.MaxResponseBytes = req.MaxResponseBytes;
        target.UpdatedAtUtc = now;
        return target;
    }

    private static HttpToolDto ToDto(HttpToolDefinition t) => new(
        t.Id,
        t.Name,
        t.DisplayName,
        t.Description,
        t.Method,
        t.UrlTemplate,
        t.Parameters,
        t.QueryParams,
        t.Headers,
        t.BodyTemplate,
        t.AuthType,
        t.AuthMask,
        !string.IsNullOrWhiteSpace(t.EncryptedAuthConfig),
        t.TimeoutSeconds,
        t.MaxResponseBytes,
        t.CreatedAtUtc,
        t.UpdatedAtUtc);
}
