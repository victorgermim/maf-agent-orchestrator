using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Server.Adapters.Outbound.Maf;
using MafOrchestrator.Server.Adapters.Outbound.Persistence;
using MafOrchestrator.Server.Adapters.Outbound.Security;
using MafOrchestrator.Server.Adapters.Outbound.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Xunit;
using AiChatResponse = Microsoft.Extensions.AI.ChatResponse;

namespace MafOrchestrator.Tests;

public sealed class MafWorkflowExecutorTests
{
    [Fact]
    public async Task Single_Mode_Invokes_Custom_Http_Tool_And_Streams_Trace()
    {
        var httpTool = new HttpToolDefinition
        {
            Id = Guid.NewGuid(),
            Name = "get_weather",
            DisplayName = "Get Weather",
            Description = "Returns weather for a city",
            Method = HttpToolMethod.GET,
            UrlTemplate = "https://weather.example.com/{{city}}",
            Parameters = [new ToolParameterDefinition { Name = "city", Type = ParameterValueType.String, Required = true }]
        };

        var wf = new WorkflowDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Weather Single",
            Slug = "weather-single",
            Mode = OrchestrationMode.Single,
            EntryAgentKey = "weather-bot",
            Agents =
            [
                new AgentDefinition
                {
                    Key = "weather-bot",
                    Name = "Weather Bot",
                    SystemPrompt = "Answer weather queries using get_weather.",
                    HttpToolIds = [httpTool.Id]
                }
            ]
        };

        var fakeChat = new ScriptedChatClient((messages, options) =>
        {
            var hasToolResult = messages.Any(m => m.Contents.OfType<FunctionResultContent>().Any());
            if (!hasToolResult)
            {
                return new AiChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    new FunctionCallContent("call-1", "get_weather", new Dictionary<string, object?> { ["city"] = "Tokyo" })
                ]))
                {
                    Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5, TotalTokenCount = 15 }
                };
            }

            return new AiChatResponse(new ChatMessage(ChatRole.Assistant, "Tokyo is 22C and sunny."))
            {
                Usage = new UsageDetails { InputTokenCount = 20, OutputTokenCount = 8, TotalTokenCount = 28 }
            };
        });

        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"tempC":22,"condition":"sunny"}""", Encoding.UTF8, "application/json")
            }));

        var events = await ExecuteWithFakeChatAsync(wf, [httpTool], fakeChat, handler, TestContext.Current.CancellationToken);

        var toolCall = Assert.Single(events, e => e.Type == "tool_call");
        Assert.Equal("get_weather", toolCall.ToolName);
        Assert.Equal("http", toolCall.Source);

        var toolResult = Assert.Single(events, e => e.Type == "tool_result");
        Assert.True(toolResult.Success);
        Assert.Contains("sunny", toolResult.ResultPreview);

        var done = Assert.Single(events, e => e.Type == "done");
        Assert.Equal("Tokyo is 22C and sunny.", done.Text);
        Assert.Equal("weather-bot", done.FinalAgentKey);
        Assert.Equal(30, done.TotalInputTokens);
        Assert.Equal(13, done.TotalOutputTokens);
    }

    [Fact]
    public async Task Handoff_Mode_Routes_From_Entry_Agent_To_Configured_Specialist()
    {
        var wf = new WorkflowDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Handoff Demo",
            Slug = "handoff-demo",
            Mode = OrchestrationMode.Handoff,
            EntryAgentKey = "triage",
            MaxHandoffs = 4,
            Agents =
            [
                new AgentDefinition { Key = "triage", Name = "Triage", SystemPrompt = "Route requests.", Order = 0 },
                new AgentDefinition { Key = "specialist", Name = "Specialist", SystemPrompt = "Solve technical issue.", Order = 1 }
            ],
            HandoffRoutes =
            [
                new HandoffRouteDefinition { FromAgentKey = "triage", ToAgentKey = "specialist", Reason = "Technical issue" }
            ]
        };

        var fakeChat = new ScriptedChatClient((messages, options) =>
        {
            var handoffTool = options?.Tools?.OfType<AIFunctionDeclaration>()
                .FirstOrDefault(t => t.Name.StartsWith("handoff_to_", StringComparison.OrdinalIgnoreCase));

            if (handoffTool is not null && !messages.Any(m => m.Contents.OfType<FunctionResultContent>().Any()))
            {
                return new AiChatResponse(new ChatMessage(ChatRole.Assistant,
                [
                    new FunctionCallContent("hf-1", handoffTool.Name, new Dictionary<string, object?>())
                ]));
            }

            return new AiChatResponse(new ChatMessage(ChatRole.Assistant, "Specialist resolved the technical issue."));
        });

        var events = await ExecuteWithFakeChatAsync(wf, [], fakeChat, ct: TestContext.Current.CancellationToken);

        var handoff = Assert.Single(events, e => e.Type == "handoff");
        Assert.Equal("triage", handoff.FromAgentKey);
        Assert.Equal("specialist", handoff.ToAgentKey);

        var done = Assert.Single(events, e => e.Type == "done");
        Assert.Equal("specialist", done.FinalAgentKey);
        Assert.Contains("Specialist resolved", done.Text);
    }

    [Fact]
    public async Task Sequential_And_Concurrent_Modes_Execute_All_Agents()
    {
        var seqWf = new WorkflowDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Seq Demo",
            Slug = "seq-demo",
            Mode = OrchestrationMode.Sequential,
            EntryAgentKey = "step-1",
            Agents =
            [
                new AgentDefinition { Key = "step-1", Name = "Step One", SystemPrompt = "First", Order = 0 },
                new AgentDefinition { Key = "step-2", Name = "Step Two", SystemPrompt = "Second", Order = 1 }
            ]
        };

        var callCounter = 0;
        var seqChat = new ScriptedChatClient((messages, _) =>
        {
            var n = Interlocked.Increment(ref callCounter);
            return new AiChatResponse(new ChatMessage(ChatRole.Assistant, $"Output-{n}"));
        });

        var seqEvents = await ExecuteWithFakeChatAsync(seqWf, [], seqChat, ct: TestContext.Current.CancellationToken);
        var seqDone = Assert.Single(seqEvents, e => e.Type == "done");
        Assert.Equal("step-2", seqDone.FinalAgentKey);
        Assert.Equal("Output-2", seqDone.Text);

        var concWf = new WorkflowDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Conc Demo",
            Slug = "conc-demo",
            Mode = OrchestrationMode.Concurrent,
            EntryAgentKey = "alpha",
            Agents =
            [
                new AgentDefinition { Key = "alpha", Name = "Alpha", SystemPrompt = "Alpha view", Order = 0 },
                new AgentDefinition { Key = "beta", Name = "Beta", SystemPrompt = "Beta view", Order = 1 }
            ]
        };

        var concCounter = 0;
        var concChat = new ScriptedChatClient((_, _) =>
        {
            var n = Interlocked.Increment(ref concCounter);
            return new AiChatResponse(new ChatMessage(ChatRole.Assistant, $"View-{n}"));
        });

        var concEvents = await ExecuteWithFakeChatAsync(concWf, [], concChat, ct: TestContext.Current.CancellationToken);
        var concDone = Assert.Single(concEvents, e => e.Type == "done");
        Assert.Contains("### Alpha", concDone.Text);
        Assert.Contains("### Beta", concDone.Text);
    }

    private static async Task<List<ExecutionStreamEvent>> ExecuteWithFakeChatAsync(
        WorkflowDefinition wf,
        List<HttpToolDefinition> httpTools,
        IChatClient fakeChat,
        HttpMessageHandler? httpHandler = null,
        CancellationToken ct = default)
    {
        var dbOpts = new DbContextOptionsBuilder<OrchestratorDbContext>()
            .UseInMemoryDatabase($"maf-test-{Guid.NewGuid()}")
            .Options;
        await using var db = new OrchestratorDbContext(dbOpts);
        foreach (var t in httpTools) db.HttpTools.Add(t);
        await db.SaveChangesAsync(ct);

        var store = new PostgresOrchestratorStore(db);
        var protector = new AesSecretProtector(Options.Create(new SecurityOptions()));
        var httpRunner = new HttpToolRunner(
            new SingleHandlerHttpClientFactory(httpHandler ?? new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))),
            Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));
        var mcpClient = new McpStreamableHttpClient(
            new SingleHandlerHttpClientFactory(new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))),
            Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));

        var snapshot = new WorkflowExecutionSnapshot(
            wf.Id, wf.Name, wf.Slug, wf.Mode, wf.EntryAgentKey,
            wf.DefaultProviderId, wf.DefaultModel, wf.MaxHandoffs,
            wf.Agents, wf.HandoffRoutes, httpTools, []);

        var plan = new ResolvedWorkflowPlan(
            snapshot,
            new Dictionary<Guid, LlmProviderProfile>(),
            null,
            [],
            "Hello",
            Guid.NewGuid(),
            null);

        var factory = new FakeChatClientFactory(fakeChat, protector);
        var agentFactory = new MafAgentFactory(store, protector, httpRunner, mcpClient, factory);
        var executor = new MafWorkflowExecutor(agentFactory);

        var list = new List<ExecutionStreamEvent>();
        await foreach (var ev in executor.ExecuteStreamAsync(plan, ct))
        {
            list.Add(ev);
        }
        return list;
    }

    private sealed class FakeChatClientFactory(IChatClient client, ISecretProtector protector)
        : ChatClientFactory(protector, Options.Create(new DefaultLlmOptions()))
    {
        public override (IChatClient Client, string Model) CreateForAgent(
            AgentDefinition agent,
            WorkflowExecutionSnapshot snapshot,
            IReadOnlyDictionary<Guid, LlmProviderProfile> providersById,
            LlmProviderProfile? fallbackProvider)
            => (client, "fake-model");
    }

    private sealed class ScriptedChatClient(Func<IList<ChatMessage>, ChatOptions?, AiChatResponse> respond) : IChatClient
    {
        public ChatClientMetadata Metadata { get; } = new("fake", null, "fake-model");

        public Task<AiChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult(respond(messages.ToList(), options));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var response = respond(messages.ToList(), options);
            foreach (var msg in response.Messages)
            {
                var update = new ChatResponseUpdate(msg.Role, msg.Contents)
                {
                    AuthorName = msg.AuthorName
                };
                yield return update;
            }

            if (response.Usage is not null)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [new UsageContent(response.Usage)]);
            }

            await Task.CompletedTask;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
