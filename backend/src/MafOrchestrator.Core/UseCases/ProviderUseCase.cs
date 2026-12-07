using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public sealed class ProviderUseCase(
    IOrchestratorStore store,
    ISecretProtector protector,
    ILlmConnectionTester tester) : IProviderUseCase
{
    public async Task<List<LlmProviderDto>> ListAsync(CancellationToken ct = default)
    {
        var list = await store.GetProvidersAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<LlmProviderDto> CreateAsync(UpsertLlmProviderRequest req, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var provider = new LlmProviderProfile
        {
            Id = Guid.NewGuid(),
            Name = req.Name.Trim(),
            ProviderType = req.ProviderType,
            BaseUrl = string.IsNullOrWhiteSpace(req.BaseUrl) ? null : req.BaseUrl.Trim(),
            DefaultModel = req.DefaultModel.Trim(),
            IsDefault = req.IsDefault,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        if (!string.IsNullOrWhiteSpace(req.ApiKey))
        {
            provider.EncryptedApiKey = protector.Protect(req.ApiKey.Trim());
            provider.ApiKeyMask = protector.Mask(req.ApiKey.Trim());
        }

        ToolValidator.ValidateProvider(provider);
        await store.SaveProviderAsync(provider, req.IsDefault, ct);
        return ToDto(provider);
    }

    public async Task<LlmProviderDto> UpdateAsync(Guid id, UpsertLlmProviderRequest req, CancellationToken ct = default)
    {
        var provider = await store.GetProviderAsync(id, ct)
            ?? throw new KeyNotFoundException($"Provider '{id}' not found.");

        provider.Name = req.Name.Trim();
        provider.ProviderType = req.ProviderType;
        provider.BaseUrl = string.IsNullOrWhiteSpace(req.BaseUrl) ? null : req.BaseUrl.Trim();
        provider.DefaultModel = req.DefaultModel.Trim();
        provider.IsDefault = req.IsDefault;
        provider.UpdatedAtUtc = DateTimeOffset.UtcNow;

        if (req.ClearApiKey)
        {
            provider.EncryptedApiKey = null;
            provider.ApiKeyMask = null;
        }
        else if (!string.IsNullOrWhiteSpace(req.ApiKey))
        {
            provider.EncryptedApiKey = protector.Protect(req.ApiKey.Trim());
            provider.ApiKeyMask = protector.Mask(req.ApiKey.Trim());
        }

        ToolValidator.ValidateProvider(provider);
        await store.SaveProviderAsync(provider, req.IsDefault, ct);
        return ToDto(provider);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await store.DeleteProviderAsync(id, ct);

    public async Task<LlmConnectionTestResult> TestAsync(Guid id, CancellationToken ct = default)
    {
        var provider = await store.GetProviderAsync(id, ct)
            ?? throw new KeyNotFoundException($"Provider '{id}' not found.");

        var apiKey = string.IsNullOrWhiteSpace(provider.EncryptedApiKey)
            ? null
            : protector.Unprotect(provider.EncryptedApiKey);

        if (string.IsNullOrWhiteSpace(apiKey) && provider.ProviderType != LlmProviderType.OpenAICompatible)
        {
            throw new DomainValidationException("Provider does not have an API key configured.");
        }

        return await tester.TestAsync(provider, apiKey, ct);
    }

    private static LlmProviderDto ToDto(LlmProviderProfile p) => new(
        p.Id,
        p.Name,
        p.ProviderType,
        p.BaseUrl,
        p.DefaultModel,
        p.ApiKeyMask,
        !string.IsNullOrWhiteSpace(p.EncryptedApiKey),
        p.IsDefault,
        p.CreatedAtUtc,
        p.UpdatedAtUtc);
}
