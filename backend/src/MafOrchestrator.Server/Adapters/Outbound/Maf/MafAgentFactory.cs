using System.Text;
using System.Threading.Channels;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Core.UseCases;
using MafOrchestrator.Server.Adapters.Outbound.Tools;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace MafOrchestrator.Server.Adapters.Outbound.Maf;

/// <summary>
/// Resolved and instantiated <see cref="ChatClientAgent"/> map ready for workflow execution.
/// </summary>
public sealed record BuiltWorkflowAgents(
    IReadOnlyList<AgentDefinition> OrderedDefs,
    IReadOnlyDictionary<string, ChatClientAgent> Agents,
    IReadOnlyDictionary<string, AgentDefinition> DefsByKey,
    string EntryKey);

/// <summary>
/// Constructs <see cref="ChatClientAgent"/> instances from workflow configuration and binds
/// Built-in, HTTP API, and MCP tools wrapped in <see cref="ObservingAIFunction"/>.
/// </summary>
public sealed class MafAgentFactory(
    IOrchestratorStore store,
    ISecretProtector protector,
    IHttpToolRunner httpToolRunner,
    IMcpClientService mcpClient,
    ChatClientFactory chatClientFactory)
{
    public async Task<BuiltWorkflowAgents> BuildAsync(
        ResolvedWorkflowPlan plan,
        ChannelWriter<ExecutionStreamEvent> writer,
        List<ToolTraceItem> toolTraces,
        CancellationToken ct = default)
    {
        var snapshot = plan.Snapshot;

        var httpIds = snapshot.HttpTools.Select(t => t.Id).Distinct().ToList();
        var liveHttpById = httpIds.Count > 0
            ? (await store.GetHttpToolsByIdsAsync(httpIds, ct)).ToDictionary(t => t.Id)
            : new Dictionary<Guid, HttpToolDefinition>();

        var mcpIds = snapshot.McpServers.Select(s => s.Id).Distinct().ToList();
        var liveMcpById = mcpIds.Count > 0
            ? (await store.GetMcpServersByIdsAsync(mcpIds, ct)).ToDictionary(s => s.Id)
            : new Dictionary<Guid, McpServerDefinition>();

        var orderedDefs = snapshot.Agents.OrderBy(a => a.Order).ToList();
        var builtAgents = new Dictionary<string, ChatClientAgent>(StringComparer.Ordinal);
        var defByKey = new Dictionary<string, AgentDefinition>(StringComparer.Ordinal);

        foreach (var def in orderedDefs)
        {
            defByKey[def.Key] = def;
            var (chatClient, _) = chatClientFactory.CreateForAgent(
                def,
                snapshot,
                plan.ProvidersById,
                plan.FallbackProvider);

            var tools = BuildAgentTools(def, snapshot, liveHttpById, liveMcpById, plan.Context, writer, toolTraces);

            var basePrompt = string.IsNullOrWhiteSpace(def.SystemPrompt)
                ? $"You are {def.Name}. {def.Description}"
                : def.SystemPrompt;
            var effectivePrompt = EnrichPromptWithContext(basePrompt, plan.Context);

            var agentOptions = new ChatClientAgentOptions
            {
                Id = def.Key,
                Name = def.Name,
                Description = string.IsNullOrWhiteSpace(def.Description) ? def.Name : def.Description,
                ChatOptions = new ChatOptions
                {
                    Instructions = effectivePrompt,
                    Temperature = def.Temperature,
                    TopP = def.TopP,
                    MaxOutputTokens = def.MaxTokens,
                    Tools = tools
                }
            };

            builtAgents[def.Key] = new ChatClientAgent(chatClient, agentOptions);
        }

        var entryKey = defByKey.ContainsKey(snapshot.EntryAgentKey)
            ? snapshot.EntryAgentKey
            : orderedDefs[0].Key;

        return new BuiltWorkflowAgents(orderedDefs, builtAgents, defByKey, entryKey);
    }

    private IList<AITool> BuildAgentTools(
        AgentDefinition agent,
        WorkflowExecutionSnapshot snapshot,
        Dictionary<Guid, HttpToolDefinition> liveHttpById,
        Dictionary<Guid, McpServerDefinition> liveMcpById,
        IReadOnlyDictionary<string, string>? context,
        ChannelWriter<ExecutionStreamEvent> writer,
        List<ToolTraceItem> traceCollector)
    {
        var tools = new List<AITool>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var builtInName in agent.BuiltInToolNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var fn = BuiltInToolCatalog.CreateFunction(builtInName);
            if (fn is not null && usedNames.Add(fn.Name))
            {
                tools.Add(new ObservingAIFunction(fn, agent.Key, "builtin", writer, traceCollector));
            }
        }

        var snapshotHttpById = snapshot.HttpTools.ToDictionary(t => t.Id);
        foreach (var toolId in agent.HttpToolIds.Distinct())
        {
            if (!snapshotHttpById.TryGetValue(toolId, out var snapTool))
            {
                continue;
            }

            AuthConfigPayload? auth = null;
            if (liveHttpById.TryGetValue(toolId, out var liveTool) && !string.IsNullOrWhiteSpace(liveTool.EncryptedAuthConfig))
            {
                auth = AuthConfigHelper.Unprotect(protector, liveTool.EncryptedAuthConfig);
            }

            if (usedNames.Add(snapTool.Name))
            {
                var fn = new HttpApiAIFunction(snapTool, auth, httpToolRunner, context);
                tools.Add(new ObservingAIFunction(fn, agent.Key, "http", writer, traceCollector));
            }
        }

        var snapshotMcpById = snapshot.McpServers.ToDictionary(s => s.Id);
        foreach (var mcpRef in agent.McpToolRefs)
        {
            if (!snapshotMcpById.TryGetValue(mcpRef.ServerId, out var snapServer))
            {
                continue;
            }

            var descriptor = snapServer.DiscoveredTools.FirstOrDefault(
                t => string.Equals(t.Name, mcpRef.ToolName, StringComparison.OrdinalIgnoreCase) && t.Enabled);
            if (descriptor is null)
            {
                continue;
            }

            AuthConfigPayload? auth = null;
            if (liveMcpById.TryGetValue(mcpRef.ServerId, out var liveServer) && !string.IsNullOrWhiteSpace(liveServer.EncryptedAuthConfig))
            {
                auth = AuthConfigHelper.Unprotect(protector, liveServer.EncryptedAuthConfig);
            }

            var exposedName = usedNames.Add(descriptor.Name)
                ? descriptor.Name
                : $"{snapServer.Slug}_{descriptor.Name}";

            if (usedNames.Add(exposedName) || exposedName == descriptor.Name)
            {
                var fn = new McpRemoteAIFunction(exposedName, snapServer, descriptor, auth, mcpClient);
                tools.Add(new ObservingAIFunction(fn, agent.Key, "mcp", writer, traceCollector));
            }
        }

        return tools;
    }

    private static string EnrichPromptWithContext(string prompt, IReadOnlyDictionary<string, string>? context)
    {
        if (context is null || context.Count == 0)
        {
            return prompt;
        }

        var resolved = prompt;
        foreach (var kv in context)
        {
            resolved = resolved.Replace("{{" + kv.Key + "}}", kv.Value, StringComparison.OrdinalIgnoreCase);
        }

        var sb = new StringBuilder(resolved);
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine("[Channel Context]");
        foreach (var kv in context)
        {
            sb.Append("- ").Append(kv.Key).Append(": ").AppendLine(kv.Value);
        }
        return sb.ToString();
    }
}
