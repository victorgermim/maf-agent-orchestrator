# Frontend — Next.js App Router Studio

The Studio UI lets users configure LLM providers, custom HTTP API tools, remote MCP servers, multi-agent topologies, immutable releases, and pluggable messaging channels, plus test executions live via Server-Sent Events (SSE).

## Folder Structure

```text
frontend/src/
├── app/
│   ├── layout.tsx                   # App shell + SidebarNav
│   ├── page.tsx                     # Workflows list & creation wizard
│   ├── workflows/[id]/page.tsx      # Workflow Studio host (Topology, Playground, Releases & API tabs)
│   ├── providers/page.tsx           # LLM Providers (OpenAI, Azure OpenAI, OpenAI-Compatible / Ollama)
│   ├── tools/page.tsx               # Custom HTTP API Tools + Schema builder + Run Test runner
│   ├── mcps/page.tsx                # Remote MCP Servers (Streamable HTTP) + live tool discovery
│   └── channels/page.tsx            # Messaging Channels (Chatwoot preset, Generic Webhook, Simulator)
│
├── components/
│   ├── ui.tsx                       # Shared primitives (MasterDetailLayout, KeyValueEditor, Field, Btn, Banner)
│   ├── auth-config-editor.tsx       # Unified auth form (None, Bearer, API Key Header/Query, Basic, Custom)
│   ├── sidebar-nav.tsx              # Primary left navigation
│   └── studio/
│       ├── agent-canvas.tsx         # Interactive React Flow n8n-style draggable & connectable agent canvas
│       ├── topology-tab.tsx         # Canvas toolbar, plain-English modes & simplified side inspector
│       ├── playground-tab.tsx       # Live SSE streaming chat + expandable tool/handoff/token inspector
│       └── releases-tab.tsx         # Immutable release snapshots, rollback & API key management
│
└── lib/
    ├── types.ts                     # TypeScript contracts mirroring backend Ports/Contracts
    └── api.ts                       # Typed REST + SSE fetch client
```

## Commands

```bash
npm install
npm run dev        # Start development server at http://localhost:3000
npm run typecheck  # Run tsc --noEmit
npm run build      # Production build (standalone output)
```
