# Microsoft Agent Framework (MAF) Patterns in This Repo

This guide highlights where and how **`Microsoft.Agents.AI` (`1.26.0`)** and **`Microsoft.Agents.AI.Workflows`** are used inside the outbound MAF & Tools adapters.

---

## 1. Dynamic `ChatClientAgent` Construction

See [`MafAgentFactory.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Maf/MafAgentFactory.cs).

Instead of hardcoding agent roles or C# classes per persona, each database-backed `AgentDefinition` is materialized on the fly into a `ChatClientAgent`:

- Resolves the agent's `IChatClient` (OpenAI, Azure OpenAI, or any OpenAI-Compatible endpoint via [`ChatClientFactory.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Maf/ChatClientFactory.cs)).
- Injects runtime channel/API `Context` both via `{{key}}` template substitution and an appended `[Channel Context]` prompt block.
- Binds three tool sources onto `ChatOptions.Tools`:
  1. **Built-in Utilities** ([`BuiltInToolCatalog.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/BuiltInToolCatalog.cs)) created via `AIFunctionFactory.Create(...)`.
  2. **Custom HTTP API Tools** (`HttpApiAIFunction : AIFunction` in [`HttpToolRunner.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/HttpToolRunner.cs)) with dynamically generated JSON Schemas ([`JsonSchemaBuilder.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/JsonSchemaBuilder.cs)).
  3. **Remote MCP Tools** (`McpRemoteAIFunction : AIFunction` in [`McpStreamableHttpClient.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/McpStreamableHttpClient.cs)) discovered and invoked via the official `ModelContextProtocol` C# SDK (`HttpClientTransport` + `McpClient.CreateAsync`).

---

## 2. Transparent Tool Tracing (`DelegatingAIFunction`)

See [`ObservingAIFunction.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/ObservingAIFunction.cs).

Every bound `AIFunction` is wrapped in `ObservingAIFunction : DelegatingAIFunction`. Whenever Microsoft Agent Framework invokes a tool during a run, the decorator emits live `tool_call` and `tool_result` events into the SSE `ChannelWriter<ExecutionStreamEvent>` without modifying tool behavior or schema signatures.

---

## 3. Executing All 4 Topologies

See [`MafWorkflowExecutor.cs`](../backend/src/MafOrchestrator.Server/Adapters/Outbound/Maf/MafWorkflowExecutor.cs).

| Mode | MAF API Used | Behavior |
| :--- | :--- | :--- |
| **Single** | `entry.RunStreamingAsync(chatMessages)` | Streams directly from the entry `ChatClientAgent`. |
| **Handoff** | `AgentWorkflowBuilder.CreateHandoffBuilderWith(entryAgent)` + `.WithHandoff(from, to, reason)` | Lets agents dynamically transfer control across user-defined directed routes with a `MaxHandoffs` safety cap. |
| **Sequential** | `AgentWorkflowBuilder.BuildSequential(agents)` | Chains agents in configured `Order` so each stage passes context to the next. |
| **Concurrent** | `AgentWorkflowBuilder.BuildConcurrent(agents)` | Fans out to all agents in parallel and aggregates each agent's section in the final response. |

Multi-agent workflows (`Handoff`, `Sequential`, `Concurrent`) are executed via:

```csharp
await using var run = await InProcessExecution.RunStreamingAsync(workflow, chatMessages, cancellationToken: ct);
await run.TrySendMessageAsync(new TurnToken(emitEvents: true));

await foreach (var evt in run.WatchStreamAsync(ct))
{
    // Streams AgentResponseUpdateEvent deltas, handoff transitions, token usage, and final WorkflowOutputEvent
}
```

---

## 4. Deterministic Testing Without Live API Keys

See [`MafWorkflowExecutorTests.cs`](../backend/tests/MafOrchestrator.Tests/MafWorkflowExecutorTests.cs).

All 4 modes (including tool invocation and handoff routing via `handoff_to_*` function declarations) are covered deterministically using a scripted in-process `IChatClient`.
