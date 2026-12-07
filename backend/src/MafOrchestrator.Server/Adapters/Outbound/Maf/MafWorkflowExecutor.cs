using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace MafOrchestrator.Server.Adapters.Outbound.Maf;

/// <summary>
/// Outbound adapter executing workflows via Microsoft Agent Framework (MAF).
/// Dispatches Single, Handoff, Sequential, and Concurrent topologies and streams live SSE events.
/// </summary>
public sealed class MafWorkflowExecutor(MafAgentFactory agentFactory) : IAgentWorkflowExecutor
{
    public async IAsyncEnumerable<ExecutionStreamEvent> ExecuteStreamAsync(
        ResolvedWorkflowPlan plan,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var snapshot = plan.Snapshot;
        var sw = Stopwatch.StartNew();

        yield return new ExecutionStreamEvent(
            Type: "run_started",
            SessionId: plan.SessionId,
            WorkflowSlug: snapshot.Slug,
            Mode: snapshot.Mode.ToString(),
            ReleaseVersion: plan.ReleaseVersion);

        var channel = Channel.CreateUnbounded<ExecutionStreamEvent>();
        var toolTraces = new List<ToolTraceItem>();
        var handoffTraces = new List<HandoffTraceItem>();
        var usageByAgent = new Dictionary<string, (string Name, long In, long Out)>(StringComparer.Ordinal);

        var runnerTask = Task.Run(async () =>
        {
            try
            {
                await RunInternalAsync(
                    plan,
                    channel.Writer,
                    toolTraces,
                    handoffTraces,
                    usageByAgent,
                    sw,
                    ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                channel.Writer.TryWrite(new ExecutionStreamEvent(
                    Type: "error",
                    Code: "cancelled",
                    Message: "Execution was cancelled."));
            }
            catch (Exception ex)
            {
                channel.Writer.TryWrite(new ExecutionStreamEvent(
                    Type: "error",
                    Code: "execution_error",
                    Message: ex.Message));
            }
            finally
            {
                channel.Writer.TryComplete();
            }
        }, ct);

        await foreach (var ev in channel.Reader.ReadAllAsync(ct))
        {
            yield return ev;
        }

        await runnerTask;
    }

    private async Task RunInternalAsync(
        ResolvedWorkflowPlan plan,
        ChannelWriter<ExecutionStreamEvent> writer,
        List<ToolTraceItem> toolTraces,
        List<HandoffTraceItem> handoffTraces,
        Dictionary<string, (string Name, long In, long Out)> usageByAgent,
        Stopwatch sw,
        CancellationToken ct)
    {
        var snapshot = plan.Snapshot;
        var built = await agentFactory.BuildAsync(plan, writer, toolTraces, ct);
        var orderedDefs = built.OrderedDefs;
        var builtAgents = built.Agents;
        var defByKey = built.DefsByKey;
        var entryKey = built.EntryKey;

        var chatMessages = BuildChatHistory(plan.History, plan.UserMessage);
        var finalAgentKey = entryKey;
        var finalAgentName = defByKey[entryKey].Name;
        var textByAgent = new Dictionary<string, StringBuilder>(StringComparer.Ordinal);

        if (snapshot.Mode == OrchestrationMode.Single || orderedDefs.Count == 1)
        {
            var entry = builtAgents[entryKey];
            writer.TryWrite(new ExecutionStreamEvent(Type: "agent_started", AgentKey: entryKey, AgentName: finalAgentName));
            var sb = new StringBuilder();
            textByAgent[entryKey] = sb;

            await foreach (var update in entry.RunStreamingAsync(chatMessages, cancellationToken: ct))
            {
                ProcessAgentUpdate(update, entryKey, finalAgentName, sb, writer, usageByAgent);
            }
        }
        else
        {
            var workflow = BuildMafWorkflow(snapshot, orderedDefs, builtAgents, defByKey, entryKey);
            await using var run = await InProcessExecution.RunStreamingAsync(workflow, chatMessages, cancellationToken: ct);
            await run.TrySendMessageAsync(new TurnToken(emitEvents: true));

            string? currentAgentKey = null;
            var handoffCount = 0;
            List<ChatMessage>? workflowOutputMessages = null;

            await foreach (var evt in run.WatchStreamAsync(ct))
            {
                if (evt is AgentResponseUpdateEvent updateEvt)
                {
                    var resolvedKey = ResolveAgentKey(updateEvt, defByKey, currentAgentKey ?? entryKey);
                    var resolvedName = defByKey.TryGetValue(resolvedKey, out var d) ? d.Name : resolvedKey;

                    if (!string.Equals(currentAgentKey, resolvedKey, StringComparison.Ordinal))
                    {
                        if (currentAgentKey is not null && snapshot.Mode == OrchestrationMode.Handoff)
                        {
                            handoffCount++;
                            var reason = snapshot.HandoffRoutes
                                .FirstOrDefault(r => r.FromAgentKey == currentAgentKey && r.ToAgentKey == resolvedKey)
                                ?.Reason;
                            var h = new HandoffTraceItem(currentAgentKey, resolvedKey, reason);
                            handoffTraces.Add(h);

                            writer.TryWrite(new ExecutionStreamEvent(
                                Type: "handoff",
                                FromAgentKey: currentAgentKey,
                                ToAgentKey: resolvedKey,
                                Reason: reason));

                            if (handoffCount > snapshot.MaxHandoffs)
                            {
                                throw new InvalidOperationException($"Exceeded maximum handoff limit ({snapshot.MaxHandoffs}).");
                            }
                        }

                        currentAgentKey = resolvedKey;
                        writer.TryWrite(new ExecutionStreamEvent(
                            Type: "agent_started",
                            AgentKey: resolvedKey,
                            AgentName: resolvedName));
                    }

                    finalAgentKey = resolvedKey;
                    finalAgentName = resolvedName;

                    if (!textByAgent.TryGetValue(resolvedKey, out var sb))
                    {
                        sb = new StringBuilder();
                        textByAgent[resolvedKey] = sb;
                    }

                    ProcessAgentUpdate(updateEvt.Update, resolvedKey, resolvedName, sb, writer, usageByAgent);
                }
                else if (evt is WorkflowOutputEvent outputEvt)
                {
                    if (outputEvt.Is<List<ChatMessage>>(out var msgs))
                    {
                        workflowOutputMessages = msgs;
                    }
                }
            }

            if (textByAgent.Values.All(b => b.Length == 0) && workflowOutputMessages is { Count: > 0 })
            {
                var lastAssistant = workflowOutputMessages.LastOrDefault(m => m.Role == ChatRole.Assistant);
                if (lastAssistant is not null && !string.IsNullOrEmpty(lastAssistant.Text))
                {
                    var key = ResolveAgentKeyByName(lastAssistant.AuthorName, defByKey) ?? finalAgentKey;
                    var name = defByKey.TryGetValue(key, out var d) ? d.Name : finalAgentName;
                    finalAgentKey = key;
                    finalAgentName = name;
                    textByAgent[key] = new StringBuilder(lastAssistant.Text);
                    writer.TryWrite(new ExecutionStreamEvent(
                        Type: "delta",
                        AgentKey: key,
                        AgentName: name,
                        Text: lastAssistant.Text));
                }
            }
        }

        sw.Stop();

        string finalText;
        if (snapshot.Mode == OrchestrationMode.Concurrent && textByAgent.Count > 1)
        {
            finalText = string.Join("\n\n", orderedDefs
                .Where(d => textByAgent.TryGetValue(d.Key, out var b) && b.Length > 0)
                .Select(d => $"### {d.Name}\n{textByAgent[d.Key]}"));
        }
        else if (textByAgent.TryGetValue(finalAgentKey, out var finalSb) && finalSb.Length > 0)
        {
            finalText = finalSb.ToString();
        }
        else
        {
            var lastNonEmpty = textByAgent.LastOrDefault(kv => kv.Value.Length > 0);
            finalText = lastNonEmpty.Value?.ToString() ?? string.Empty;
        }

        var agentUsage = usageByAgent.Select(kv => new AgentUsageSummary(
            kv.Key,
            kv.Value.Name,
            kv.Value.In,
            kv.Value.Out,
            kv.Value.In + kv.Value.Out)).ToList();

        writer.TryWrite(new ExecutionStreamEvent(
            Type: "done",
            SessionId: plan.SessionId,
            WorkflowSlug: snapshot.Slug,
            Mode: snapshot.Mode.ToString(),
            ReleaseVersion: plan.ReleaseVersion,
            FinalAgentKey: finalAgentKey,
            FinalAgentName: finalAgentName,
            Text: finalText,
            TotalInputTokens: agentUsage.Sum(u => u.InputTokens),
            TotalOutputTokens: agentUsage.Sum(u => u.OutputTokens),
            DurationMs: sw.ElapsedMilliseconds,
            AgentUsage: agentUsage,
            ToolCalls: toolTraces,
            Handoffs: handoffTraces));
    }

    private static Workflow BuildMafWorkflow(
        WorkflowExecutionSnapshot snapshot,
        IReadOnlyList<AgentDefinition> orderedDefs,
        IReadOnlyDictionary<string, ChatClientAgent> builtAgents,
        IReadOnlyDictionary<string, AgentDefinition> defByKey,
        string entryKey)
    {
        switch (snapshot.Mode)
        {
            case OrchestrationMode.Sequential:
                return AgentWorkflowBuilder.BuildSequential(
                    orderedDefs.Select(d => (AIAgent)builtAgents[d.Key]));

            case OrchestrationMode.Concurrent:
                return AgentWorkflowBuilder.BuildConcurrent(
                    orderedDefs.Select(d => (AIAgent)builtAgents[d.Key]));

            case OrchestrationMode.Handoff:
            default:
            {
                var entryAgent = builtAgents[entryKey];
                var builder = AgentWorkflowBuilder
                    .CreateHandoffBuilderWith(entryAgent)
                    .EmitAgentResponseUpdateEvents(true);

                if (snapshot.HandoffRoutes.Count > 0)
                {
                    foreach (var route in snapshot.HandoffRoutes)
                    {
                        if (builtAgents.TryGetValue(route.FromAgentKey, out var fromAgent) &&
                            builtAgents.TryGetValue(route.ToAgentKey, out var toAgent))
                        {
                            var reason = string.IsNullOrWhiteSpace(route.Reason)
                                ? $"Transfer conversation to {defByKey[route.ToAgentKey].Name}."
                                : route.Reason;
                            builder.WithHandoff(fromAgent, toAgent, reason);
                        }
                    }
                }
                else
                {
                    var targets = orderedDefs
                        .Where(d => d.Key != entryKey)
                        .Select(d => (AIAgent)builtAgents[d.Key])
                        .ToList();
                    if (targets.Count > 0)
                    {
                        builder.WithHandoffs(entryAgent, targets);
                    }
                }

                return builder.Build();
            }
        }
    }

    private static void ProcessAgentUpdate(
        AgentResponseUpdate update,
        string agentKey,
        string agentName,
        StringBuilder sb,
        ChannelWriter<ExecutionStreamEvent> writer,
        Dictionary<string, (string Name, long In, long Out)> usageByAgent)
    {
        if (!string.IsNullOrEmpty(update.Text))
        {
            sb.Append(update.Text);
            writer.TryWrite(new ExecutionStreamEvent(
                Type: "delta",
                AgentKey: agentKey,
                AgentName: agentName,
                Text: update.Text));
        }

        foreach (var content in update.Contents)
        {
            if (content is UsageContent usage && usage.Details is not null)
            {
                var inTokens = usage.Details.InputTokenCount ?? 0;
                var outTokens = usage.Details.OutputTokenCount ?? 0;

                if (usageByAgent.TryGetValue(agentKey, out var existing))
                {
                    usageByAgent[agentKey] = (agentName, existing.In + inTokens, existing.Out + outTokens);
                }
                else
                {
                    usageByAgent[agentKey] = (agentName, inTokens, outTokens);
                }

                writer.TryWrite(new ExecutionStreamEvent(
                    Type: "usage",
                    AgentKey: agentKey,
                    AgentName: agentName,
                    InputTokens: inTokens,
                    OutputTokens: outTokens,
                    TotalTokens: inTokens + outTokens));
            }
        }
    }

    private static List<ChatMessage> BuildChatHistory(IReadOnlyList<ConversationMessage> history, string userMessage)
    {
        var messages = new List<ChatMessage>(history.Count + 1);
        foreach (var msg in history)
        {
            var role = msg.Role switch
            {
                MessageRole.Assistant => ChatRole.Assistant,
                MessageRole.System => ChatRole.System,
                _ => ChatRole.User
            };
            messages.Add(new ChatMessage(role, msg.Content));
        }

        messages.Add(new ChatMessage(ChatRole.User, userMessage));
        return messages;
    }

    private static string ResolveAgentKey(
        AgentResponseUpdateEvent updateEvt,
        IReadOnlyDictionary<string, AgentDefinition> defByKey,
        string fallbackKey)
    {
        if (!string.IsNullOrWhiteSpace(updateEvt.Update.AgentId) && defByKey.ContainsKey(updateEvt.Update.AgentId))
        {
            return updateEvt.Update.AgentId;
        }

        if (!string.IsNullOrWhiteSpace(updateEvt.ExecutorId))
        {
            if (defByKey.ContainsKey(updateEvt.ExecutorId))
            {
                return updateEvt.ExecutorId;
            }

            var matched = defByKey.Keys.FirstOrDefault(k =>
                updateEvt.ExecutorId.StartsWith(k, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                return matched;
            }
        }

        return ResolveAgentKeyByName(updateEvt.Update.AuthorName, defByKey) ?? fallbackKey;
    }

    private static string? ResolveAgentKeyByName(string? authorName, IReadOnlyDictionary<string, AgentDefinition> defByKey)
    {
        if (string.IsNullOrWhiteSpace(authorName)) return null;
        return defByKey.Values.FirstOrDefault(d =>
            string.Equals(d.Name, authorName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(d.Key, authorName, StringComparison.OrdinalIgnoreCase))?.Key;
    }
}
