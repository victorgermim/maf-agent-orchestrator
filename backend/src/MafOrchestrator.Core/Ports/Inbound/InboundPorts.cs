using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;

namespace MafOrchestrator.Core.Ports.Inbound;

/// <summary>
/// Driving port for managing LLM provider profiles.
/// </summary>
public interface IProviderUseCase
{
    Task<List<LlmProviderDto>> ListAsync(CancellationToken ct = default);
    Task<LlmProviderDto> CreateAsync(UpsertLlmProviderRequest req, CancellationToken ct = default);
    Task<LlmProviderDto> UpdateAsync(Guid id, UpsertLlmProviderRequest req, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<LlmConnectionTestResult> TestAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Driving port for managing and testing custom HTTP API tools.
/// </summary>
public interface IHttpToolUseCase
{
    Task<List<HttpToolDto>> ListAsync(CancellationToken ct = default);
    Task<HttpToolDto> CreateAsync(UpsertHttpToolRequest req, CancellationToken ct = default);
    Task<HttpToolDto> UpdateAsync(Guid id, UpsertHttpToolRequest req, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<HttpToolExecutionResult> TestSavedAsync(Guid id, TestHttpToolRequest req, CancellationToken ct = default);
    Task<HttpToolExecutionResult> TestInlineAsync(TestHttpToolRequest req, CancellationToken ct = default);
}

/// <summary>
/// Driving port for managing MCP servers and discovering their tools.
/// </summary>
public interface IMcpServerUseCase
{
    Task<List<McpServerDto>> ListAsync(CancellationToken ct = default);
    Task<McpServerDto> CreateAsync(UpsertMcpServerRequest req, CancellationToken ct = default);
    Task<McpServerDto> UpdateAsync(Guid id, UpsertMcpServerRequest req, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<McpServerDto> DiscoverAndSaveAsync(Guid id, CancellationToken ct = default);
    Task<McpDiscoveryResult> DiscoverInlineAsync(DiscoverMcpInlineRequest req, CancellationToken ct = default);
}

/// <summary>
/// Driving port for managing workflows, immutable releases, and API keys.
/// </summary>
public interface IWorkflowUseCase
{
    Task<List<WorkflowSummaryDto>> ListAsync(CancellationToken ct = default);
    Task<WorkflowDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<WorkflowDto> CreateAsync(UpsertWorkflowRequest req, CancellationToken ct = default);
    Task<WorkflowDto> UpdateAsync(Guid id, UpsertWorkflowRequest req, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<List<WorkflowReleaseDto>> ListReleasesAsync(Guid workflowId, CancellationToken ct = default);
    Task<WorkflowReleaseDto> CreateReleaseAsync(Guid workflowId, CreateReleaseRequest req, CancellationToken ct = default);
    Task<WorkflowReleaseDto> ActivateReleaseAsync(Guid workflowId, Guid releaseId, CancellationToken ct = default);
    Task<GeneratedApiKeyDto> GenerateApiKeyAsync(Guid workflowId, CancellationToken ct = default);
    Task RevokeApiKeyAsync(Guid workflowId, CancellationToken ct = default);
    Task<WorkflowExecutionSnapshot> BuildExecutionSnapshotAsync(WorkflowDefinition wf, CancellationToken ct = default);
}

/// <summary>
/// Driving port for executing sandbox and live workflow conversations.
/// </summary>
public interface IChatOrchestrationUseCase
{
    IAsyncEnumerable<ExecutionStreamEvent> RunSandboxStreamAsync(
        Guid workflowId,
        ChatRequest request,
        CancellationToken ct = default);

    IAsyncEnumerable<ExecutionStreamEvent> RunLiveStreamAsync(
        string workflowSlug,
        string? providedApiKey,
        ChatRequest request,
        CancellationToken ct = default);

    Task<ChatResponse> RunSandboxAsync(Guid workflowId, ChatRequest request, CancellationToken ct = default);
    Task<ChatResponse> RunLiveAsync(string workflowSlug, string? providedApiKey, ChatRequest request, CancellationToken ct = default);
    Task<List<ConversationSessionDto>> ListSessionsAsync(Guid workflowId, CancellationToken ct = default);
    Task<bool> DeleteSessionAsync(Guid workflowId, Guid sessionId, CancellationToken ct = default);
}

/// <summary>
/// Driving port for managing pluggable messaging channels and handling inbound webhooks.
/// </summary>
public interface IChannelUseCase
{
    Task<List<ChannelDto>> ListAsync(CancellationToken ct = default);
    Task<ChannelDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<ChannelDto> CreateAsync(UpsertChannelRequest req, CancellationToken ct = default);
    Task<ChannelDto> UpdateAsync(Guid id, UpsertChannelRequest req, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<WebhookHandleResult> HandleWebhookAsync(
        string channelSlug,
        string? providedSecret,
        string rawJsonBody,
        CancellationToken ct = default);
    Task<WebhookHandleResult> SimulateAsync(
        Guid channelId,
        SimulateChannelRequest request,
        CancellationToken ct = default);
}
