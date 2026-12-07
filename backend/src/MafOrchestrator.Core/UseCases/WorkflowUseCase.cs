using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public sealed class WorkflowUseCase(IOrchestratorStore store) : IWorkflowUseCase
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<List<WorkflowSummaryDto>> ListAsync(CancellationToken ct = default)
    {
        var workflows = await store.GetWorkflowsAsync(ct);
        var result = new List<WorkflowSummaryDto>(workflows.Count);
        foreach (var wf in workflows)
        {
            int? liveVersion = null;
            if (wf.LiveReleaseId.HasValue)
            {
                var rel = await store.GetReleaseAsync(wf.Id, wf.LiveReleaseId.Value, ct);
                liveVersion = rel?.VersionNumber;
            }

            result.Add(new WorkflowSummaryDto(
                wf.Id,
                wf.Name,
                wf.Slug,
                wf.Description,
                wf.Mode,
                wf.Agents.Count,
                liveVersion,
                !string.IsNullOrWhiteSpace(wf.ApiKeyHash),
                wf.ApiKeyPrefix,
                wf.UpdatedAtUtc));
        }

        return result;
    }

    public async Task<WorkflowDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(id, ct)
            ?? throw new KeyNotFoundException($"Workflow '{id}' not found.");

        int? liveVersion = null;
        if (wf.LiveReleaseId.HasValue)
        {
            var rel = await store.GetReleaseAsync(wf.Id, wf.LiveReleaseId.Value, ct);
            liveVersion = rel?.VersionNumber;
        }

        return ToDto(wf, liveVersion);
    }

    public async Task<WorkflowDto> CreateAsync(UpsertWorkflowRequest req, CancellationToken ct = default)
    {
        var slug = req.Slug.Trim().ToLowerInvariant();
        var existing = await store.GetWorkflowBySlugAsync(slug, ct);
        if (existing is not null)
        {
            throw new DomainValidationException($"A workflow with slug '{slug}' already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var wf = MapToEntity(new WorkflowDefinition { Id = Guid.NewGuid(), CreatedAtUtc = now }, req, now);
        WorkflowValidator.Validate(wf);
        await store.SaveWorkflowAsync(wf, ct);
        return ToDto(wf, null);
    }

    public async Task<WorkflowDto> UpdateAsync(Guid id, UpsertWorkflowRequest req, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(id, ct)
            ?? throw new KeyNotFoundException($"Workflow '{id}' not found.");

        var slug = req.Slug.Trim().ToLowerInvariant();
        var slugOwner = await store.GetWorkflowBySlugAsync(slug, ct);
        if (slugOwner is not null && slugOwner.Id != id)
        {
            throw new DomainValidationException($"Another workflow already uses slug '{slug}'.");
        }

        MapToEntity(wf, req, DateTimeOffset.UtcNow);
        WorkflowValidator.Validate(wf);
        await store.SaveWorkflowAsync(wf, ct);

        int? liveVersion = null;
        if (wf.LiveReleaseId.HasValue)
        {
            var rel = await store.GetReleaseAsync(wf.Id, wf.LiveReleaseId.Value, ct);
            liveVersion = rel?.VersionNumber;
        }

        return ToDto(wf, liveVersion);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await store.DeleteWorkflowAsync(id, ct);

    public async Task<List<WorkflowReleaseDto>> ListReleasesAsync(Guid workflowId, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(workflowId, ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowId}' not found.");
        var releases = await store.GetReleasesAsync(workflowId, ct);
        return releases.Select(r => new WorkflowReleaseDto(
            r.Id, r.WorkflowId, r.VersionNumber, r.Notes, r.SnapshotJson, wf.LiveReleaseId == r.Id, r.CreatedAtUtc)).ToList();
    }

    public async Task<WorkflowReleaseDto> CreateReleaseAsync(Guid workflowId, CreateReleaseRequest req, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(workflowId, ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowId}' not found.");

        WorkflowValidator.Validate(wf);

        var snapshot = await BuildExecutionSnapshotAsync(wf, ct);
        var versionNumber = await store.GetNextReleaseVersionAsync(workflowId, ct);
        var release = new WorkflowRelease
        {
            Id = Guid.NewGuid(),
            WorkflowId = workflowId,
            VersionNumber = versionNumber,
            Notes = req.Notes?.Trim() ?? string.Empty,
            SnapshotJson = JsonSerializer.Serialize(snapshot, JsonOpts),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        await store.SaveReleaseAsync(release, ct);

        if (!wf.LiveReleaseId.HasValue)
        {
            wf.LiveReleaseId = release.Id;
            wf.UpdatedAtUtc = DateTimeOffset.UtcNow;
            await store.SaveWorkflowAsync(wf, ct);
        }

        return new WorkflowReleaseDto(
            release.Id,
            release.WorkflowId,
            release.VersionNumber,
            release.Notes,
            release.SnapshotJson,
            wf.LiveReleaseId == release.Id,
            release.CreatedAtUtc);
    }

    public async Task<WorkflowReleaseDto> ActivateReleaseAsync(Guid workflowId, Guid releaseId, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(workflowId, ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowId}' not found.");
        var release = await store.GetReleaseAsync(workflowId, releaseId, ct)
            ?? throw new KeyNotFoundException($"Release '{releaseId}' not found.");

        wf.LiveReleaseId = release.Id;
        wf.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await store.SaveWorkflowAsync(wf, ct);

        return new WorkflowReleaseDto(
            release.Id, release.WorkflowId, release.VersionNumber, release.Notes, release.SnapshotJson, true, release.CreatedAtUtc);
    }

    public async Task<GeneratedApiKeyDto> GenerateApiKeyAsync(Guid workflowId, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(workflowId, ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowId}' not found.");

        var randomBytes = RandomNumberGenerator.GetBytes(24);
        var rawKey = "maf_" + Convert.ToBase64String(randomBytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var prefix = rawKey[..12];

        wf.ApiKeyHash = ComputeSha256Hex(rawKey);
        wf.ApiKeyPrefix = prefix;
        wf.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await store.SaveWorkflowAsync(wf, ct);

        return new GeneratedApiKeyDto(rawKey, prefix);
    }

    public async Task RevokeApiKeyAsync(Guid workflowId, CancellationToken ct = default)
    {
        var wf = await store.GetWorkflowAsync(workflowId, ct)
            ?? throw new KeyNotFoundException($"Workflow '{workflowId}' not found.");

        wf.ApiKeyHash = null;
        wf.ApiKeyPrefix = null;
        wf.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await store.SaveWorkflowAsync(wf, ct);
    }

    public async Task<WorkflowExecutionSnapshot> BuildExecutionSnapshotAsync(WorkflowDefinition wf, CancellationToken ct = default)
    {
        var httpIds = wf.Agents.SelectMany(a => a.HttpToolIds).Distinct().ToList();
        var mcpIds = wf.Agents.SelectMany(a => a.McpToolRefs.Select(r => r.ServerId)).Distinct().ToList();

        var httpTools = httpIds.Count > 0 ? await store.GetHttpToolsByIdsAsync(httpIds, ct) : [];
        var mcpServers = mcpIds.Count > 0 ? await store.GetMcpServersByIdsAsync(mcpIds, ct) : [];

        var sanitizedHttp = httpTools.Select(t => new HttpToolDefinition
        {
            Id = t.Id,
            Name = t.Name,
            DisplayName = t.DisplayName,
            Description = t.Description,
            Method = t.Method,
            UrlTemplate = t.UrlTemplate,
            Parameters = t.Parameters,
            QueryParams = t.QueryParams,
            Headers = t.Headers,
            BodyTemplate = t.BodyTemplate,
            AuthType = t.AuthType,
            TimeoutSeconds = t.TimeoutSeconds,
            MaxResponseBytes = t.MaxResponseBytes
        }).ToList();

        var sanitizedMcp = mcpServers.Select(s => new McpServerDefinition
        {
            Id = s.Id,
            Name = s.Name,
            Slug = s.Slug,
            Description = s.Description,
            EndpointUrl = s.EndpointUrl,
            AuthType = s.AuthType,
            DiscoveredTools = s.DiscoveredTools
        }).ToList();

        return new WorkflowExecutionSnapshot(
            wf.Id,
            wf.Name,
            wf.Slug,
            wf.Mode,
            wf.EntryAgentKey,
            wf.DefaultProviderId,
            wf.DefaultModel,
            wf.MaxHandoffs,
            wf.Agents,
            wf.HandoffRoutes,
            sanitizedHttp,
            sanitizedMcp);
    }

    public static bool VerifyApiKey(WorkflowDefinition workflow, string? providedApiKey)
    {
        if (string.IsNullOrWhiteSpace(workflow.ApiKeyHash))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(providedApiKey))
        {
            return false;
        }

        var providedHash = ComputeSha256Hex(providedApiKey.Trim());
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(providedHash),
            Encoding.UTF8.GetBytes(workflow.ApiKeyHash));
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }

    private static WorkflowDefinition MapToEntity(WorkflowDefinition target, UpsertWorkflowRequest req, DateTimeOffset now)
    {
        target.Name = req.Name.Trim();
        target.Slug = req.Slug.Trim().ToLowerInvariant();
        target.Description = req.Description.Trim();
        target.Mode = req.Mode;
        target.EntryAgentKey = req.EntryAgentKey.Trim();
        target.DefaultProviderId = req.DefaultProviderId;
        target.DefaultModel = string.IsNullOrWhiteSpace(req.DefaultModel) ? null : req.DefaultModel.Trim();
        target.MaxHandoffs = req.MaxHandoffs;
        target.Agents = req.Agents;
        target.HandoffRoutes = req.HandoffRoutes ?? [];
        target.UpdatedAtUtc = now;
        return target;
    }

    private static WorkflowDto ToDto(WorkflowDefinition wf, int? liveVersionNumber) => new(
        wf.Id,
        wf.Name,
        wf.Slug,
        wf.Description,
        wf.Mode,
        wf.EntryAgentKey,
        wf.DefaultProviderId,
        wf.DefaultModel,
        wf.MaxHandoffs,
        !string.IsNullOrWhiteSpace(wf.ApiKeyHash),
        wf.ApiKeyPrefix,
        wf.Agents,
        wf.HandoffRoutes,
        wf.LiveReleaseId,
        liveVersionNumber,
        wf.CreatedAtUtc,
        wf.UpdatedAtUtc);
}
