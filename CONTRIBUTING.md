# Contributing to MAF Agent Orchestrator

Thanks for checking out **MAF Agent Orchestrator**! Contributions, bug reports, and new adapter examples are very welcome.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 22+](https://nodejs.org/)
- [Docker Desktop / Docker Engine](https://www.docker.com/) (for PostgreSQL 17)

## Local Development

```bash
# 1. Start PostgreSQL
docker compose up -d

# 2. Run the .NET 10 backend (applies EF migrations and seeds starter workflows)
dotnet run --project backend/src/MafOrchestrator.Server

# 3. Run the Next.js Studio
cd frontend
npm install
npm run dev
```

## Running Verification Checks

All warnings in `.NET` are treated as errors (`Directory.Build.props`). Before opening a PR, verify both stacks:

```bash
# Backend build + tests (from repository root)
dotnet build MafAgentOrchestrator.slnx
dotnet test --project backend/tests/MafOrchestrator.Tests/MafOrchestrator.Tests.csproj --no-build

# Frontend typecheck + production build (from frontend/)
npm run typecheck
npm run build
```

## Architectural Rule (Hexagonal Boundary)

`MafOrchestrator.Core` must remain **100% free of external framework and infrastructure packages** (no EF Core, ASP.NET Core, `Microsoft.Agents.AI`, `ModelContextProtocol`, `Scalar`, or HTTP client SDKs). This constraint is enforced automatically by [`ArchitectureBoundaryTests.cs`](backend/tests/MafOrchestrator.Tests/ArchitectureBoundaryTests.cs).

- **Add a new domain rule or workflow capability**: Define ports in `MafOrchestrator.Core/Ports/` and implement orchestration logic in `MafOrchestrator.Core/UseCases/`.
- **Add a new messaging channel preset**: Extend `ChannelProviderType` / parser logic in `ChannelUseCase.cs` and outbound formatting in `Adapters/Outbound/Channels/HttpChannelReplySender.cs`, then register any preset UI helpers in `frontend/src/app/channels/page.tsx`.
- **Add a new outbound adapter** (e.g., storage, LLM provider, secret protector): Implement the corresponding `OutboundPorts.cs` interface inside `MafOrchestrator.Server/Adapters/Outbound/` and wire it in `Composition/HexagonalCompositionExtensions.cs`.
