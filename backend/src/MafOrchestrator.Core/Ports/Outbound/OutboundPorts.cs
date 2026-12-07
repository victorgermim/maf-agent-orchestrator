using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;

namespace MafOrchestrator.Core.Ports.Outbound;

/// <summary>
/// Driven port for persisting workflows, releases, tools, MCP servers, providers, and sessions.
/// </summary>
public interface IOrchestratorStore
{
    Task<List<LlmProviderProfile>> GetProvidersAsync(CancellationToken ct = default);
    Task<LlmProviderProfile?> GetProviderAsync(Guid id, CancellationToken ct = default);
    Task<LlmProviderProfile?> GetDefaultProviderAsync(CancellationToken ct = default);
    Task SaveProviderAsync(LlmProviderProfile provider, bool clearOtherDefaults, CancellationToken ct = default);
    Task<bool> DeleteProviderAsync(Guid id, CancellationToken ct = default);

    Task<List<HttpToolDefinition>> GetHttpToolsAsync(CancellationToken ct = default);
    Task<HttpToolDefinition?> GetHttpToolAsync(Guid id, CancellationToken ct = default);
    Task<List<HttpToolDefinition>> GetHttpToolsByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    Task SaveHttpToolAsync(HttpToolDefinition tool, CancellationToken ct = default);
    Task<bool> DeleteHttpToolAsync(Guid id, CancellationToken ct = default);

    Task<List<McpServerDefinition>> GetMcpServersAsync(CancellationToken ct = default);
    Task<McpServerDefinition?> GetMcpServerAsync(Guid id, CancellationToken ct = default);
    Task<List<McpServerDefinition>> GetMcpServersByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct = default);
    Task SaveMcpServerAsync(McpServerDefinition server, CancellationToken ct = default);
    Task<bool> DeleteMcpServerAsync(Guid id, CancellationToken ct = default);

    Task<List<WorkflowDefinition>> GetWorkflowsAsync(CancellationToken ct = default);
    Task<WorkflowDefinition?> GetWorkflowAsync(Guid id, CancellationToken ct = default);
    Task<WorkflowDefinition?> GetWorkflowBySlugAsync(string slug, CancellationToken ct = default);
    Task SaveWorkflowAsync(WorkflowDefinition workflow, CancellationToken ct = default);
    Task<bool> DeleteWorkflowAsync(Guid id, CancellationToken ct = default);

    Task<List<WorkflowRelease>> GetReleasesAsync(Guid workflowId, CancellationToken ct = default);
    Task<WorkflowRelease?> GetReleaseAsync(Guid workflowId, Guid releaseId, CancellationToken ct = default);
    Task<int> GetNextReleaseVersionAsync(Guid workflowId, CancellationToken ct = default);
    Task SaveReleaseAsync(WorkflowRelease release, CancellationToken ct = default);

    Task<List<ConversationSession>> GetSessionsAsync(Guid workflowId, CancellationToken ct = default);
    Task<ConversationSession?> GetSessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<ConversationSession?> GetSessionByExternalIdAsync(Guid workflowId, string externalSessionId, CancellationToken ct = default);
    Task<bool> HasExternalMessageAsync(Guid sessionId, string externalMessageId, CancellationToken ct = default);
    Task<ConversationMessage?> FindAssistantReplyForExternalMessageAsync(Guid sessionId, string externalMessageId, CancellationToken ct = default);
    Task SaveSessionAsync(ConversationSession session, CancellationToken ct = default);
    Task AddMessageAsync(ConversationMessage message, CancellationToken ct = default);
    Task<bool> DeleteSessionAsync(Guid workflowId, Guid sessionId, CancellationToken ct = default);

    Task<List<ChannelConnection>> GetChannelsAsync(CancellationToken ct = default);
    Task<ChannelConnection?> GetChannelAsync(Guid id, CancellationToken ct = default);
    Task<ChannelConnection?> GetChannelBySlugAsync(string slug, CancellationToken ct = default);
    Task SaveChannelAsync(ChannelConnection channel, CancellationToken ct = default);
    Task<bool> DeleteChannelAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Driven port for authenticated encryption of stored API keys and tool credentials.
/// </summary>
public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string ciphertext);
    string Mask(string plaintext);
}

/// <summary>
/// Driven port for executing user-defined REST API tools.
/// </summary>
public interface IHttpToolRunner
{
    Task<HttpToolExecutionResult> ExecuteAsync(
        HttpToolDefinition tool,
        AuthConfigPayload? decryptedAuth,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken ct = default);
}

/// <summary>
/// Driven port for MCP Streamable HTTP discovery and tool invocation.
/// </summary>
public interface IMcpClientService
{
    Task<McpDiscoveryResult> DiscoverToolsAsync(
        string endpointUrl,
        ToolAuthType authType,
        AuthConfigPayload? decryptedAuth,
        CancellationToken ct = default);

    Task<string> CallToolAsync(
        string endpointUrl,
        ToolAuthType authType,
        AuthConfigPayload? decryptedAuth,
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken ct = default);
}

/// <summary>
/// Driven port for probing LLM provider connectivity.
/// </summary>
public interface ILlmConnectionTester
{
    Task<LlmConnectionTestResult> TestAsync(
        LlmProviderProfile provider,
        string? decryptedApiKey,
        CancellationToken ct = default);
}

/// <summary>
/// Driven port exposing local non-HTTP built-in utilities.
/// </summary>
public interface IBuiltInToolCatalog
{
    IReadOnlyList<BuiltInToolDescriptor> List();
}

/// <summary>
/// Driven port for executing multi-agent workflows (implemented by Microsoft Agent Framework).
/// </summary>
public interface IAgentWorkflowExecutor
{
    IAsyncEnumerable<ExecutionStreamEvent> ExecuteStreamAsync(
        ResolvedWorkflowPlan plan,
        CancellationToken ct = default);
}

/// <summary>
/// Driven port for serializing concurrent turns on the same conversation session.
/// </summary>
public interface ISessionLockManager
{
    Task<IAsyncDisposable> AcquireAsync(string lockKey, CancellationToken ct = default);
}

/// <summary>
/// Driven port for sending outbound replies back to a messaging provider (Chatwoot, Generic Webhook, etc.).
/// </summary>
public interface IChannelReplySender
{
    Task<(bool Success, string? Error)> SendReplyAsync(
        ChannelConnection channel,
        AuthConfigPayload? decryptedAuth,
        ChannelReplyPayload reply,
        CancellationToken ct = default);
}

/// <summary>
/// Driven port for queueing asynchronous channel webhook processing.
/// </summary>
public interface IBackgroundChannelDispatcher
{
    ValueTask EnqueueAsync(BackgroundChannelJob job, CancellationToken ct = default);
}
