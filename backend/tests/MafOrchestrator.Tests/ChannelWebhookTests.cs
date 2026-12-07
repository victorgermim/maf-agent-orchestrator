using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Core.UseCases;
using MafOrchestrator.Server.Adapters.Outbound.Channels;
using MafOrchestrator.Server.Adapters.Outbound.Concurrency;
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

public sealed class ChannelWebhookTests
{
    [Fact]
    public async Task Chatwoot_Incoming_Webhook_Persists_ExternalSession_Deduplicates_And_Sends_Reply()
    {
        var ct = TestContext.Current.CancellationToken;
        string? capturedReplyUrl = null;
        string? capturedToken = null;
        string? capturedBody = null;
        var llmCalls = 0;

        var outboundHandler = new StubHttpMessageHandler(async (req, token) =>
        {
            capturedReplyUrl = req.RequestUri!.AbsoluteUri;
            capturedToken = req.Headers.GetValues("api_access_token").Single();
            capturedBody = await req.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":999}""", Encoding.UTF8, "application/json")
            };
        });

        await using var ctx = await CreateHarnessAsync(
            (_, options) =>
            {
                Interlocked.Increment(ref llmCalls);
                Assert.Contains("Alice", options?.Instructions ?? string.Empty);
                return new AiChatResponse(new ChatMessage(ChatRole.Assistant, "Hi Alice! Your order is ready."));
            },
            outboundHandler,
            ct);

        var channel = await ctx.Channels.CreateAsync(new UpsertChannelRequest(
            "Chatwoot Bot",
            "chatwoot-test",
            "Test Chatwoot",
            ChannelType.Chatwoot,
            ctx.WorkflowId,
            UseWorkingDraft: true,
            Enabled: true,
            AsyncProcessing: false,
            InboundSecret: "cw-secret-123",
            ClearInboundSecret: false,
            AuthType: ToolAuthType.ApiKeyHeader,
            AuthConfig: new AuthConfigPayload(null, "api_access_token", "cw-api-tok", null, null, null),
            ClearAuthSecret: false,
            ChatwootConfig: new ChatwootChannelConfig
            {
                BaseUrl = "https://chatwoot.example.com",
                IgnoreNonIncoming = true,
                OnlyWhenStatuses = ["pending"]
            },
            GenericConfig: null), ct);

        var chatwootPayload = """
        {
          "event": "message_created",
          "id": 7001,
          "content": "Where is my order?",
          "message_type": "incoming",
          "private": false,
          "sender": { "id": 12, "name": "Alice", "type": "contact" },
          "account": { "id": 5 },
          "conversation": { "id": 300, "status": "pending" }
        }
        """;

        // 1. Unauthorized secret throws
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            ctx.Channels.HandleWebhookAsync("chatwoot-test", "wrong-secret", chatwootPayload, ct));

        // 2. Valid incoming webhook invokes workflow and dispatches reply
        var first = await ctx.Channels.HandleWebhookAsync("chatwoot-test", "cw-secret-123", chatwootPayload, ct);
        Assert.Equal("replied", first.Status);
        Assert.True(first.ReplyDispatched);
        Assert.Equal("chatwoot:300", first.ExternalSessionId);
        Assert.Equal("https://chatwoot.example.com/api/v1/accounts/5/conversations/300/messages", capturedReplyUrl);
        Assert.Equal("cw-api-tok", capturedToken);
        Assert.Contains("Hi Alice! Your order is ready.", capturedBody);
        Assert.Equal(1, llmCalls);

        // 3. Duplicate externalMessageId deduplicates without calling LLM again
        var duplicate = await ctx.Channels.HandleWebhookAsync("chatwoot-test", "cw-secret-123", chatwootPayload, ct);
        Assert.Equal("deduplicated", duplicate.Status);
        Assert.False(duplicate.ReplyDispatched);
        Assert.Equal(first.SessionId, duplicate.SessionId);
        Assert.Equal(1, llmCalls);

        // 4. Outgoing/bot echo message is ignored cleanly
        var outgoingPayload = """
        {
          "event": "message_created",
          "id": 7002,
          "content": "Hi Alice! Your order is ready.",
          "message_type": "outgoing",
          "sender": { "id": 1, "name": "Bot", "type": "agent_bot" },
          "account": { "id": 5 },
          "conversation": { "id": 300, "status": "pending" }
        }
        """;
        var ignored = await ctx.Channels.HandleWebhookAsync("chatwoot-test", "cw-secret-123", outgoingPayload, ct);
        Assert.Equal("ignored", ignored.Status);
        Assert.Equal(1, llmCalls);
    }

    [Fact]
    public async Task Generic_Webhook_Maps_DotPaths_Context_And_Fires_Outbound_Callback()
    {
        var ct = TestContext.Current.CancellationToken;
        string? callbackUrl = null;
        string? callbackBody = null;
        string? bearer = null;

        var outboundHandler = new StubHttpMessageHandler(async (req, token) =>
        {
            callbackUrl = req.RequestUri!.AbsoluteUri;
            bearer = req.Headers.Authorization?.Parameter;
            callbackBody = await req.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await using var ctx = await CreateHarnessAsync(
            (messages, _) =>
            {
                var userHistoryCount = messages.Count(m => m.Role == ChatRole.User);
                return new AiChatResponse(new ChatMessage(ChatRole.Assistant, $"Turn-{userHistoryCount}: Echo"));
            },
            outboundHandler,
            ct);

        await ctx.Channels.CreateAsync(new UpsertChannelRequest(
            "WhatsApp Bridge",
            "wa-bridge",
            "Generic webhook channel",
            ChannelType.GenericWebhook,
            ctx.WorkflowId,
            UseWorkingDraft: true,
            Enabled: true,
            AsyncProcessing: false,
            InboundSecret: null,
            ClearInboundSecret: false,
            AuthType: ToolAuthType.Bearer,
            AuthConfig: new AuthConfigPayload("bridge-jwt", null, null, null, null, null),
            ClearAuthSecret: false,
            ChatwootConfig: null,
            GenericConfig: new GenericWebhookChannelConfig
            {
                EventFilterPath = "type",
                EventFilterValue = "text",
                MessagePath = "payload.body",
                SessionIdPath = "payload.from",
                MessageIdPath = "payload.msgId",
                ContextMappings = [new KeyValueEntry { Key = "customerName", Value = "payload.profile.name" }],
                ReplyUrlTemplate = "https://wa.example.com/send/{{rawSessionId}}",
                ReplyMethod = HttpToolMethod.POST,
                ReplyBodyTemplate = """{"to":"{{rawSessionId}}","customer":"{{customerName}}","text":"{{reply}}"}"""
            }), ct);

        var turn1Payload = """
        {
          "type": "text",
          "payload": {
            "msgId": "m-1",
            "from": "5511999990000",
            "body": "Hello",
            "profile": { "name": "Carlos" }
          }
        }
        """;

        var turn2Payload = """
        {
          "type": "text",
          "payload": {
            "msgId": "m-2",
            "from": "5511999990000",
            "body": "Follow up",
            "profile": { "name": "Carlos" }
          }
        }
        """;

        var r1 = await ctx.Channels.HandleWebhookAsync("wa-bridge", null, turn1Payload, ct);
        Assert.Equal("replied", r1.Status);
        Assert.Equal("Turn-1: Echo", r1.ReplyText);
        Assert.Equal("https://wa.example.com/send/5511999990000", callbackUrl);
        Assert.Equal("bridge-jwt", bearer);
        using var cbDoc = JsonDocument.Parse(callbackBody!);
        Assert.Equal("Carlos", cbDoc.RootElement.GetProperty("customer").GetString());
        Assert.Equal("Turn-1: Echo", cbDoc.RootElement.GetProperty("text").GetString());

        // Second message from the same externalSessionId reuses the same session & history!
        var r2 = await ctx.Channels.HandleWebhookAsync("wa-bridge", null, turn2Payload, ct);
        Assert.Equal(r1.SessionId, r2.SessionId);
        Assert.Equal("Turn-2: Echo", r2.ReplyText);
    }

    private static async Task<ChannelTestHarness> CreateHarnessAsync(
        Func<IList<ChatMessage>, ChatOptions?, AiChatResponse> respond,
        HttpMessageHandler outboundHandler,
        CancellationToken ct)
    {
        var dbOpts = new DbContextOptionsBuilder<OrchestratorDbContext>()
            .UseInMemoryDatabase($"channel-test-{Guid.NewGuid()}")
            .Options;
        var db = new OrchestratorDbContext(dbOpts);
        var store = new PostgresOrchestratorStore(db);
        var protector = new AesSecretProtector(Options.Create(new SecurityOptions()));
        var lockManager = new InMemorySessionLockManager();
        var httpFactory = new SingleHandlerHttpClientFactory(outboundHandler);

        var httpRunner = new HttpToolRunner(httpFactory, Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));
        var mcpClient = new McpStreamableHttpClient(httpFactory, Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));
        var chatFactory = new FakeChatClientFactory(new ScriptedChatClient(respond), protector);
        var agentFactory = new MafAgentFactory(store, protector, httpRunner, mcpClient, chatFactory);
        var executor = new MafWorkflowExecutor(agentFactory);

        var wfUseCase = new WorkflowUseCase(store);
        var wf = await wfUseCase.CreateAsync(new UpsertWorkflowRequest(
            "Channel Test Bot",
            "channel-test-bot",
            "Test",
            OrchestrationMode.Single,
            "assistant",
            null,
            null,
            4,
            [new AgentDefinition { Key = "assistant", Name = "Assistant", SystemPrompt = "Help {{customerName}}." }],
            []), ct);

        var chatUseCase = new ChatOrchestrationUseCase(store, wfUseCase, executor, lockManager);
        var replySender = new HttpChannelReplySender(httpFactory, Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));
        var dispatcher = new NoOpDispatcher();
        var channelUseCase = new ChannelUseCase(store, protector, chatUseCase, replySender, dispatcher);

        return new ChannelTestHarness(db, wf.Id, channelUseCase);
    }

    private sealed class ChannelTestHarness(OrchestratorDbContext db, Guid workflowId, IChannelUseCase channels) : IAsyncDisposable
    {
        public Guid WorkflowId { get; } = workflowId;
        public IChannelUseCase Channels { get; } = channels;
        public ValueTask DisposeAsync() => db.DisposeAsync();
    }

    private sealed class NoOpDispatcher : IBackgroundChannelDispatcher
    {
        public ValueTask EnqueueAsync(BackgroundChannelJob job, CancellationToken ct = default)
            => ValueTask.CompletedTask;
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
                yield return new ChatResponseUpdate(msg.Role, msg.Contents) { AuthorName = msg.AuthorName };
            }
            await Task.CompletedTask;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
