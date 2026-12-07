# MAF Agent Orchestrator

[![CI](https://github.com/victorgermim/maf-agent-orchestrator/actions/workflows/ci.yml/badge.svg)](https://github.com/victorgermim/maf-agent-orchestrator/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download)
[![Microsoft.Agents.AI](https://img.shields.io/badge/Microsoft.Agents.AI-1.26.0-0078D4)](https://github.com/microsoft/agent-framework)
[![Next.js 16](https://img.shields.io/badge/Next.js-16-000000?logo=nextdotjs)](https://nextjs.org/)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

An open-source, generic **multi-agent AI orchestration platform and visual Studio** built to showcase the **Microsoft Agent Framework (`Microsoft.Agents.AI` + `Microsoft.Agents.AI.Workflows`)** inside a clean **.NET 10 Hexagonal Modular Monolith** with **PostgreSQL 17** and **Next.js**.

Design workflows with any topology (**Single**, **Handoff**, **Sequential**, or **Concurrent**), bind your own **custom HTTP API tools** and **MCP servers (Streamable HTTP)** with full authentication support, test live with real-time **SSE execution traces**, connect **Chatwoot** or custom webhooks in **Channels**, and ship **immutable versioned releases** behind a ready-to-consume runtime API.

<!-- Demo GIF -->
<p align="center">
  <img src="docs/assets/demo.gif" alt="MAF Agent Orchestrator Studio Demo" width="900" />
</p>

---

## Repository Tour (Where to Find What)

```text
maf-agent-orchestrator/
├── backend/                          # .NET 10 Hexagonal Modular Monolith (see backend/README.md)
│   ├── src/
│   │   ├── MafOrchestrator.Core/     # Pure domain models, validation, ports, and use cases (zero external deps)
│   │   └── MafOrchestrator.Server/   # HTTP/SSE inbound adapters + MAF, MCP, HTTP, PG outbound adapters
│   ├── tests/MafOrchestrator.Tests/  # 22 unit, integration, MAF workflow & architecture boundary tests
│   └── Dockerfile
├── frontend/                         # Next.js App Router Studio & Playground (see frontend/README.md)
│   ├── src/app/                      # Workflows, Studio (/workflows/[id]), Providers, Tools, MCPs, Channels
│   └── Dockerfile
├── docs/
│   └── maf-patterns.md               # Deep dive into how Microsoft.Agents.AI topologies & tools are wired
├── .github/workflows/ci.yml          # Automated .NET build/test + Next.js typecheck/build CI
├── CONTRIBUTING.md                   # Local dev workflow & hexagonal boundary rules
└── docker-compose.yml                # Postgres (default) or full stack (--profile full)
```

---

## Studio Screenshots

| Visual Agent Canvas (n8n-style) | Custom HTTP API Tools |
| :---: | :---: |
| ![Visual Agent Canvas](docs/assets/studio-topology.png) | ![Custom HTTP API Tools](docs/assets/studio-tools.png) |
| **Drag & link agents · Team Handoff, Step-by-Step, Parallel & Solo** | **Typed JSON Schema & AES-256-GCM Auth** |

| Messaging Channels (Chatwoot & Webhooks) | Immutable Releases & Runtime API |
| :---: | :---: |
| ![Messaging Channels](docs/assets/studio-channels.png) | ![Immutable Releases](docs/assets/studio-releases.png) |
| **Chatwoot Agent Bot & Session Locks** | **Versioned Snapshots & cURL / TS / C# Snippets** |

---

## Features

- **No Mandatory Orchestrator or Fixed Roles** — Every agent, system prompt, entry point, temperature/token setting, and handoff route is 100% user-defined in the Studio.
- **4 Microsoft Agent Framework Topologies**:
  - **Single**: Focused `AIAgent.RunStreamingAsync` execution with tools.
  - **Handoff**: Dynamic agent-to-agent delegation via `AgentWorkflowBuilder.CreateHandoffBuilderWith` and customizable directed handoff routes + reasons.
  - **Sequential**: Ordered multi-agent pipeline via `AgentWorkflowBuilder.BuildSequential`.
  - **Concurrent**: Parallel multi-agent fan-out and aggregation via `AgentWorkflowBuilder.BuildConcurrent`.
- **Custom HTTP API Tools**:
  - Register any REST endpoint (`GET`, `POST`, `PUT`, `PATCH`, `DELETE`) with `{{param}}` path/query/header/JSON body templates.
  - Typed LLM parameter builder with live JSON Schema preview.
  - Encrypted authentication (`None`, `Bearer`, `API Key Header`, `API Key Query`, `Basic`, `Custom Headers`) using AES-256-GCM at rest.
  - Built-in **Run Test** runner to verify endpoints before binding them to agents.
- **MCP Servers (Streamable HTTP)**:
  - Connect any remote MCP server via the official **`ModelContextProtocol`** C# SDK (`2.3.0`) with custom auth headers, run tool discovery, toggle individual tools on/off, and bind them to any agent.
- **Built-in Local Utilities (Toggleable per Agent)**:
  - `current_datetime`, `math_evaluator` (safe recursive-descent parser), and `uuid_generator`.
- **Configurable LLM Providers**:
  - OpenAI, Azure OpenAI, and OpenAI-Compatible endpoints (OpenRouter, Groq, vLLM, local Ollama) with live connection testing.
- **Live Playground & Execution Inspector**:
  - Server-Sent Events (SSE) token streaming, live handoff transitions, expandable tool call/result payloads, latency, and per-agent token usage.
- **Immutable Releases & Public Runtime API**:
  - Snapshot working drafts into versioned releases (`v1`, `v2`, ...), promote or roll back in 1 click, optionally protect with a per-workflow API key, and consume via `/api/v1/workflows/{slug}/chat` or `/chat/stream` with `externalSessionId`, `externalMessageId` (idempotency), and `context`.
- **Pluggable Messaging Channels (Chatwoot & Generic Webhooks)**:
  - Connect **Chatwoot Agent Bots** or any custom messaging platform (WhatsApp bridges, Slack, internal chat systems) directly via the **Channels** UI — with per-session concurrency locks, webhook deduplication, async background dispatch (`202 Accepted`), and a built-in **Webhook Simulator**.

---

## Architecture (Hexagonal Modular Monolith)

The backend is structured as an explicit **Hexagonal Architecture (Ports & Adapters)** modular monolith (`MafOrchestrator.Core` + `MafOrchestrator.Server`), making the codebase easy to clone, read, and extend without microservice overhead:

```mermaid
flowchart LR
    UI["Next.js Studio & Playground<br/>(App Router + Tailwind)"] -->|REST + SSE| IN["Inbound Adapters (HTTP/SSE)<br/>(MafOrchestrator.Server/Adapters/Inbound)"]
    Channels["Chatwoot / External Channels"] -->|"/api/v1/channels/{slug}/webhook"| IN
    Consumer["External App / cURL"] -->|"/api/v1/workflows/{slug}/chat/stream"| IN
    IN --> INP["Inbound Ports<br/>(IWorkflowUseCase, IChannelUseCase, ...)"]
    INP --> CORE["Core Hexagon (MafOrchestrator.Core)<br/>Domain + Validation + UseCases<br/>(Zero External Dependencies)"]
    CORE --> OUTP["Outbound Ports<br/>(IAgentWorkflowExecutor, IChannelReplySender, ...)"]
    OUTP --> MAF["Outbound Adapter: MAF<br/>(MafAgentFactory + MafWorkflowExecutor)"]
    OUTP --> HTTP["Outbound Adapter: HTTP Tools<br/>(HttpApiAIFunction)"]
    OUTP --> MCP["Outbound Adapter: MCP SDK Client<br/>(McpRemoteAIFunction)"]
    OUTP --> REPLY["Outbound Adapter: Channels<br/>(BackgroundDispatcher + HttpChannelReplySender)"]
    OUTP --> PG["Outbound Adapter: Persistence & Security<br/>(PostgreSQL 17 + AES-256-GCM)"]
    MAF --> LLM["LLM Providers<br/>(OpenAI / Azure / Ollama / OpenRouter)"]
```

---

## How Microsoft Agent Framework is Used

If you are exploring **Microsoft Agent Framework (`Microsoft.Agents.AI` 1.26.0)**, start with [`docs/maf-patterns.md`](docs/maf-patterns.md) and these key files:

- **[`MafWorkflowExecutor.cs`](backend/src/MafOrchestrator.Server/Adapters/Outbound/Maf/MafWorkflowExecutor.cs)** — Dispatches across `RunStreamingAsync` (`Single`), `AgentWorkflowBuilder.CreateHandoffBuilderWith(...)`, `AgentWorkflowBuilder.BuildSequential(...)`, and `AgentWorkflowBuilder.BuildConcurrent(...)` via `InProcessExecution.RunStreamingAsync` + `TurnToken`.
- **[`MafAgentFactory.cs`](backend/src/MafOrchestrator.Server/Adapters/Outbound/Maf/MafAgentFactory.cs)** — Dynamically constructs `ChatClientAgent` instances from workflow definitions and binds Built-in, HTTP, and MCP tools.
- **[`HttpToolRunner.cs`](backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/HttpToolRunner.cs)** — Implements `HttpApiAIFunction : AIFunction` to expose user-defined REST APIs as strongly-schema'd tools to any MAF agent.
- **[`McpStreamableHttpClient.cs`](backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/McpStreamableHttpClient.cs)** — Connects via the official `ModelContextProtocol` C# SDK (`HttpClientTransport` + `McpClient.CreateAsync`) and wraps remote tools in `McpRemoteAIFunction : AIFunction`.
- **[`ObservingAIFunction.cs`](backend/src/MafOrchestrator.Server/Adapters/Outbound/Tools/ObservingAIFunction.cs)** — Transparent `DelegatingAIFunction` decorator streaming live `tool_call` and `tool_result` events to the Playground inspector without altering MAF execution.
- **[`MafWorkflowExecutorTests.cs`](backend/tests/MafOrchestrator.Tests/MafWorkflowExecutorTests.cs)** — Deterministic end-to-end tests executing all 4 MAF orchestration modes using an in-process `IChatClient`.

---

## Quickstart

### Option A: Local Development (Recommended for Exploring & Editing)

#### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 22+](https://nodejs.org/)
- [Docker Desktop / Docker Engine](https://www.docker.com/) (for PostgreSQL 17)

1. **Configure Environment & Start PostgreSQL**

   ```bash
   cp .env.example .env
   docker compose up -d
   ```

   Optionally set `DefaultLlm__ApiKey` (or `DefaultLlm__BaseUrl` for local Ollama) in `.env` — or configure LLM providers directly from the UI after starting.

2. **Run the .NET 10 Backend**

   Database migrations and starter data (`general-assistant`, `support-handoff-team`, and the `lookup_country_info` HTTP tool) are applied automatically on startup:

   ```bash
   dotnet run --project backend/src/MafOrchestrator.Server
   ```

   - API base URL: `http://localhost:5080`
   - Interactive OpenAPI UI (**Scalar**): `http://localhost:5080/scalar/v1` (OpenAPI spec at `/openapi/v1.json`)

3. **Run the Next.js Studio**

   ```bash
   cd frontend
   npm install
   npm run dev
   ```

   Open **`http://localhost:3000`** in your browser.

### Option B: Full Stack in Docker (Zero Local SDKs Required)

Run PostgreSQL 17, the .NET 10 backend, and the Next.js Studio together with one command:

```bash
cp .env.example .env
docker compose --profile full up --build
```

Then open **`http://localhost:3000`** (or **`http://localhost:5080/scalar/v1`** for the API explorer).

---

## Consuming a Published Workflow

1. Open any workflow in the Studio, go to **Releases & API**, and click **Create Release** (`v1`).
2. Optionally click **Generate API Key**.
3. Call the deployed streaming endpoint from any client:

```bash
curl -N -X POST "http://localhost:5080/api/v1/workflows/support-handoff-team/chat/stream" \
  -H "Content-Type: application/json" \
  -H "X-API-Key: <YOUR_WORKFLOW_API_KEY>" \
  -d '{"message": "My API integration is returning 401 unauthorized"}'
```

Or send a standard JSON request to `POST /api/v1/workflows/{slug}/chat` (optionally passing `externalSessionId`, `externalMessageId`, and `context`) to receive the complete aggregated response, active agent info, handoff trace, tool calls, and token counts.

---

## Plugging into Chatwoot & Custom Messaging Platforms

1. Open **Channels** in the Studio and select **Chatwoot Preset** (or **Generic Webhook**).
2. Choose the target workflow, paste your **Chatwoot Base URL** and **`api_access_token`**, and save.
3. Copy the generated webhook URL (`/api/v1/channels/{slug}/webhook`) and configure it as an **Agent Bot** (or Inbox Webhook) in Chatwoot.
4. Incoming customer messages automatically map `conversation.id` → `externalSessionId`, `id` → `externalMessageId` (idempotency), inject customer metadata into `[Channel Context]` (and `{{param}}` HTTP tools), and post the agent's reply back to Chatwoot.

---

## Running Tests

```bash
dotnet build MafAgentOrchestrator.slnx
dotnet test --project backend/tests/MafOrchestrator.Tests/MafOrchestrator.Tests.csproj --no-build
```

For frontend verification:

```bash
cd frontend
npm run typecheck
npm run build
```

---

## Contributing & License

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md) for guidelines and architectural boundaries.

Licensed under the [MIT](LICENSE) License.
