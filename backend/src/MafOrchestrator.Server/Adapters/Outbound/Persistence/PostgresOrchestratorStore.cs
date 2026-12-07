using System.Linq.Expressions;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Outbound;
using Microsoft.EntityFrameworkCore;

namespace MafOrchestrator.Server.Adapters.Outbound.Persistence;

public sealed class PostgresOrchestratorStore(OrchestratorDbContext db) : IOrchestratorStore
{
    public Task<List<LlmProviderProfile>> GetProvidersAsync(CancellationToken ct = default)
        => db.Providers.AsNoTracking().OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name).ToListAsync(ct);

    public Task<LlmProviderProfile?> GetProviderAsync(Guid id, CancellationToken ct = default)
        => db.Providers.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<LlmProviderProfile?> GetDefaultProviderAsync(CancellationToken ct = default)
        => await db.Providers.AsNoTracking().FirstOrDefaultAsync(p => p.IsDefault, ct)
           ?? await db.Providers.AsNoTracking().FirstOrDefaultAsync(ct);

    public async Task SaveProviderAsync(LlmProviderProfile provider, bool clearOtherDefaults, CancellationToken ct = default)
    {
        if (clearOtherDefaults)
        {
            foreach (var o in await db.Providers.Where(p => p.Id != provider.Id && p.IsDefault).ToListAsync(ct))
                o.IsDefault = false;
        }
        await UpsertAsync(db.Providers, p => p.Id == provider.Id, provider, ct);
    }

    public Task<bool> DeleteProviderAsync(Guid id, CancellationToken ct = default)
        => DeleteWhereAsync(db.Providers, p => p.Id == id, ct);

    public Task<List<HttpToolDefinition>> GetHttpToolsAsync(CancellationToken ct = default)
        => db.HttpTools.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);

    public Task<HttpToolDefinition?> GetHttpToolAsync(Guid id, CancellationToken ct = default)
        => db.HttpTools.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<List<HttpToolDefinition>> GetHttpToolsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var set = ids.ToHashSet();
        return set.Count == 0 ? [] : await db.HttpTools.AsNoTracking().Where(t => set.Contains(t.Id)).ToListAsync(ct);
    }

    public Task SaveHttpToolAsync(HttpToolDefinition tool, CancellationToken ct = default)
        => UpsertAsync(db.HttpTools, t => t.Id == tool.Id, tool, ct);

    public Task<bool> DeleteHttpToolAsync(Guid id, CancellationToken ct = default)
        => DeleteWhereAsync(db.HttpTools, t => t.Id == id, ct);

    public Task<List<McpServerDefinition>> GetMcpServersAsync(CancellationToken ct = default)
        => db.McpServers.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);

    public Task<McpServerDefinition?> GetMcpServerAsync(Guid id, CancellationToken ct = default)
        => db.McpServers.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<List<McpServerDefinition>> GetMcpServersByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var set = ids.ToHashSet();
        return set.Count == 0 ? [] : await db.McpServers.AsNoTracking().Where(s => set.Contains(s.Id)).ToListAsync(ct);
    }

    public Task SaveMcpServerAsync(McpServerDefinition server, CancellationToken ct = default)
        => UpsertAsync(db.McpServers, s => s.Id == server.Id, server, ct);

    public Task<bool> DeleteMcpServerAsync(Guid id, CancellationToken ct = default)
        => DeleteWhereAsync(db.McpServers, s => s.Id == id, ct);

    public Task<List<WorkflowDefinition>> GetWorkflowsAsync(CancellationToken ct = default)
        => db.Workflows.AsNoTracking().OrderByDescending(w => w.UpdatedAtUtc).ToListAsync(ct);

    public Task<WorkflowDefinition?> GetWorkflowAsync(Guid id, CancellationToken ct = default)
        => db.Workflows.FirstOrDefaultAsync(w => w.Id == id, ct);

    public Task<WorkflowDefinition?> GetWorkflowBySlugAsync(string slug, CancellationToken ct = default)
        => db.Workflows.FirstOrDefaultAsync(w => w.Slug == slug, ct);

    public Task SaveWorkflowAsync(WorkflowDefinition workflow, CancellationToken ct = default)
        => UpsertAsync(db.Workflows, w => w.Id == workflow.Id, workflow, ct);

    public Task<bool> DeleteWorkflowAsync(Guid id, CancellationToken ct = default)
        => DeleteWhereAsync(db.Workflows, w => w.Id == id, ct);

    public Task<List<WorkflowRelease>> GetReleasesAsync(Guid workflowId, CancellationToken ct = default)
        => db.WorkflowReleases.AsNoTracking().Where(r => r.WorkflowId == workflowId).OrderByDescending(r => r.VersionNumber).ToListAsync(ct);

    public Task<WorkflowRelease?> GetReleaseAsync(Guid workflowId, Guid releaseId, CancellationToken ct = default)
        => db.WorkflowReleases.AsNoTracking().FirstOrDefaultAsync(r => r.WorkflowId == workflowId && r.Id == releaseId, ct);

    public async Task<int> GetNextReleaseVersionAsync(Guid workflowId, CancellationToken ct = default)
        => (await db.WorkflowReleases.Where(r => r.WorkflowId == workflowId).Select(r => (int?)r.VersionNumber).MaxAsync(ct) ?? 0) + 1;

    public async Task SaveReleaseAsync(WorkflowRelease release, CancellationToken ct = default)
    {
        db.WorkflowReleases.Add(release);
        await db.SaveChangesAsync(ct);
    }

    public Task<List<ConversationSession>> GetSessionsAsync(Guid workflowId, CancellationToken ct = default)
        => db.ConversationSessions.AsNoTracking().Include(s => s.Messages)
            .Where(s => s.WorkflowId == workflowId).OrderByDescending(s => s.UpdatedAtUtc).Take(50).ToListAsync(ct);

    public Task<ConversationSession?> GetSessionAsync(Guid sessionId, CancellationToken ct = default)
        => db.ConversationSessions.Include(s => s.Messages).FirstOrDefaultAsync(s => s.Id == sessionId, ct);

    public Task<ConversationSession?> GetSessionByExternalIdAsync(Guid workflowId, string externalSessionId, CancellationToken ct = default)
        => db.ConversationSessions.Include(s => s.Messages).FirstOrDefaultAsync(
            s => s.WorkflowId == workflowId && s.ExternalSessionId == externalSessionId, ct);

    public Task<bool> HasExternalMessageAsync(Guid sessionId, string externalMessageId, CancellationToken ct = default)
        => db.ConversationMessages.AnyAsync(
            m => m.SessionId == sessionId && m.ExternalMessageId == externalMessageId && m.Role == MessageRole.User, ct);

    public Task<ConversationMessage?> FindAssistantReplyForExternalMessageAsync(Guid sessionId, string externalMessageId, CancellationToken ct = default)
        => db.ConversationMessages.AsNoTracking()
            .Where(m => m.SessionId == sessionId && m.ExternalMessageId == externalMessageId && m.Role == MessageRole.Assistant)
            .OrderByDescending(m => m.CreatedAtUtc).FirstOrDefaultAsync(ct);

    public async Task SaveSessionAsync(ConversationSession session, CancellationToken ct = default)
    {
        session.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await UpsertAsync(db.ConversationSessions, s => s.Id == session.Id, session, ct);
    }

    public async Task AddMessageAsync(ConversationMessage message, CancellationToken ct = default)
    {
        db.ConversationMessages.Add(message);
        var session = await db.ConversationSessions.FirstOrDefaultAsync(s => s.Id == message.SessionId, ct);
        if (session is not null) session.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> DeleteSessionAsync(Guid workflowId, Guid sessionId, CancellationToken ct = default)
        => DeleteWhereAsync(db.ConversationSessions, s => s.WorkflowId == workflowId && s.Id == sessionId, ct);

    public Task<List<ChannelConnection>> GetChannelsAsync(CancellationToken ct = default)
        => db.Channels.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);

    public Task<ChannelConnection?> GetChannelAsync(Guid id, CancellationToken ct = default)
        => db.Channels.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<ChannelConnection?> GetChannelBySlugAsync(string slug, CancellationToken ct = default)
        => db.Channels.FirstOrDefaultAsync(c => c.Slug == slug, ct);

    public Task SaveChannelAsync(ChannelConnection channel, CancellationToken ct = default)
        => UpsertAsync(db.Channels, c => c.Id == channel.Id, channel, ct);

    public Task<bool> DeleteChannelAsync(Guid id, CancellationToken ct = default)
        => DeleteWhereAsync(db.Channels, c => c.Id == id, ct);

    private async Task UpsertAsync<T>(DbSet<T> set, Expression<Func<T, bool>> existsPredicate, T entity, CancellationToken ct) where T : class
    {
        if (!await set.AnyAsync(existsPredicate, ct)) set.Add(entity);
        else if (db.Entry(entity).State == EntityState.Detached) set.Update(entity);
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> DeleteWhereAsync<T>(DbSet<T> set, Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
    {
        var entity = await set.FirstOrDefaultAsync(predicate, ct);
        if (entity is null) return false;
        set.Remove(entity);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
