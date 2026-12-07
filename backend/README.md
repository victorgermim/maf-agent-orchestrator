# Backend — .NET 10 Hexagonal Modular Monolith

The backend is split into two projects so business orchestration stays completely decoupled from Microsoft Agent Framework, EF Core, ASP.NET Core, and third-party SDKs.

## Project Structure

```text
backend/
├── src/
│   ├── MafOrchestrator.Core/                 # The Hexagon (zero external NuGet/framework dependencies)
│   │   ├── Domain/
│   │   │   ├── Enums.cs                      # OrchestrationMode, LlmProviderType, ToolAuthType, ChannelProviderType
│   │   │   ├── Exceptions/                   # DomainValidationException
│   │   │   ├── Models/                       # WorkflowModels, ToolModels, ChannelModels
│   │   │   └── Validation/                   # WorkflowValidator, ToolValidator
│   │   ├── Ports/
│   │   │   ├── Contracts/                    # Request/Response DTOs, SSE events, Channel contracts
│   │   │   ├── Inbound/InboundPorts.cs       # Driving ports (IWorkflowUseCase, IChatOrchestrationUseCase, IChannelUseCase, ...)
│   │   │   └── Outbound/OutboundPorts.cs     # Driven ports (IAgentWorkflowExecutor, IOrchestratorStore, IHttpToolRunner, ...)
│   │   └── UseCases/                         # Application services implementing InboundPorts
│   │
│   └── MafOrchestrator.Server/               # Adapters & Composition Root
│       ├── Adapters/
│       │   ├── Inbound/Http/                 # Minimal API endpoints + SseWriter
│       │   └── Outbound/
│       │       ├── Maf/                      # MafAgentFactory, MafWorkflowExecutor, ChatClientFactory
│       │       ├── Tools/                    # HttpToolRunner, McpStreamableHttpClient (SDK), BuiltInToolCatalog, ObservingAIFunction, HttpTemplateHelper
│       │       ├── Channels/                 # BackgroundChannelDispatcher, HttpChannelReplySender
│       │       ├── Concurrency/              # InMemorySessionLockManager
│       │       ├── Persistence/              # OrchestratorDbContext, Migrations, PostgresOrchestratorStore, StarterDataSeeder
│       │       └── Security/                 # AesSecretProtector (AES-256-GCM)
│       ├── Composition/                      # HexagonalCompositionExtensions (DI wiring)
│       └── Program.cs                        # Startup, Global ProblemDetails handler, OpenAPI + Scalar UI
│
└── tests/MafOrchestrator.Tests/              # 22 xUnit tests (including ArchitectureBoundaryTests)
```

## Key Design Guarantees

- **Strict Hexagonal Boundary**: Verified automatically by [`ArchitectureBoundaryTests.cs`](tests/MafOrchestrator.Tests/ArchitectureBoundaryTests.cs) — `MafOrchestrator.Core` never references `MafOrchestrator.Server`, EF Core, ASP.NET Core, `Microsoft.Agents.AI`, `ModelContextProtocol`, or `Scalar`.
- **Interactive API Docs**: Run the server in Development and open `http://localhost:5080/scalar/v1` for Scalar API Reference (or `/openapi/v1.json`).
- **Warnings as Errors**: Configured globally in [`Directory.Build.props`](../Directory.Build.props).

## Useful Commands

```bash
# Build solution
dotnet build ../MafAgentOrchestrator.slnx

# Run all 22 unit + architecture tests
dotnet test --project tests/MafOrchestrator.Tests/MafOrchestrator.Tests.csproj --no-build

# Run API server (http://localhost:5080)
dotnet run --project src/MafOrchestrator.Server
```
