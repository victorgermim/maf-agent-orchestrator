using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;

namespace MafOrchestrator.Core.UseCases;

public sealed class ChannelUseCase(
    IOrchestratorStore store,
    ISecretProtector protector,
    IChatOrchestrationUseCase chatUseCase,
    IChannelReplySender replySender,
    IBackgroundChannelDispatcher dispatcher) : IChannelUseCase
{
    public async Task<List<ChannelDto>> ListAsync(CancellationToken ct = default)
        => (await store.GetChannelsAsync(ct)).Select(ToDto).ToList();

    public async Task<ChannelDto> GetAsync(Guid id, CancellationToken ct = default)
        => ToDto(await store.GetChannelAsync(id, ct) ?? throw new KeyNotFoundException($"Channel '{id}' not found."));

    public async Task<ChannelDto> CreateAsync(UpsertChannelRequest req, CancellationToken ct = default)
    {
        var slug = req.Slug.Trim().ToLowerInvariant();
        if (await store.GetChannelBySlugAsync(slug, ct) is not null)
            throw new DomainValidationException($"A channel with slug '{slug}' already exists.");

        _ = await store.GetWorkflowAsync(req.WorkflowId, ct)
            ?? throw new DomainValidationException($"Target workflow '{req.WorkflowId}' does not exist.");

        var channel = new ChannelConnection { Id = Guid.NewGuid(), CreatedAtUtc = DateTimeOffset.UtcNow };
        ApplyRequest(channel, req, isNew: true);
        ToolValidator.ValidateChannel(channel);
        await store.SaveChannelAsync(channel, ct);
        return ToDto(channel);
    }

    public async Task<ChannelDto> UpdateAsync(Guid id, UpsertChannelRequest req, CancellationToken ct = default)
    {
        var channel = await store.GetChannelAsync(id, ct) ?? throw new KeyNotFoundException($"Channel '{id}' not found.");
        var slug = req.Slug.Trim().ToLowerInvariant();
        var owner = await store.GetChannelBySlugAsync(slug, ct);
        if (owner is not null && owner.Id != id)
            throw new DomainValidationException($"Another channel already uses slug '{slug}'.");

        _ = await store.GetWorkflowAsync(req.WorkflowId, ct)
            ?? throw new DomainValidationException($"Target workflow '{req.WorkflowId}' does not exist.");

        ApplyRequest(channel, req, isNew: false);
        ToolValidator.ValidateChannel(channel);
        await store.SaveChannelAsync(channel, ct);
        return ToDto(channel);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => store.DeleteChannelAsync(id, ct);

    public async Task<WebhookHandleResult> HandleWebhookAsync(
        string channelSlug,
        string? providedSecret,
        string rawJsonBody,
        CancellationToken ct = default)
    {
        var channel = await store.GetChannelBySlugAsync(channelSlug.Trim().ToLowerInvariant(), ct)
            ?? throw new KeyNotFoundException($"Channel '{channelSlug}' not found.");

        if (!channel.Enabled)
            return new WebhookHandleResult("ignored", "Channel is disabled.", null, null, null, null, null, false);

        VerifyInboundSecret(channel, providedSecret);
        return await ProcessPayloadAsync(channel, rawJsonBody, channel.AsyncProcessing, sendOutboundReply: true, ct);
    }

    public async Task<WebhookHandleResult> SimulateAsync(Guid channelId, SimulateChannelRequest request, CancellationToken ct = default)
    {
        var channel = await store.GetChannelAsync(channelId, ct) ?? throw new KeyNotFoundException($"Channel '{channelId}' not found.");
        return await ProcessPayloadAsync(channel, request.PayloadJson, allowAsyncQueue: false, request.SendOutboundReply, ct);
    }

    private async Task<WebhookHandleResult> ProcessPayloadAsync(
        ChannelConnection channel,
        string rawJsonBody,
        bool allowAsyncQueue,
        bool sendOutboundReply,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawJsonBody))
            throw new DomainValidationException("Webhook body cannot be empty.");

        ParsedMessage parsed;
        try
        {
            using var doc = JsonDocument.Parse(rawJsonBody);
            parsed = channel.ChannelType == ChannelType.Chatwoot
                ? ParseChatwoot(channel, doc.RootElement)
                : ParseGeneric(channel, doc.RootElement);
        }
        catch (JsonException ex)
        {
            throw new DomainValidationException($"Invalid JSON webhook payload: {ex.Message}");
        }

        if (parsed.IgnoreReason is not null)
            return new WebhookHandleResult("ignored", parsed.IgnoreReason, null, parsed.ExternalSessionId, parsed.ExternalMessageId, null, null, false);

        var chatReq = new ChatRequest(null, parsed.MessageText!, null, !channel.UseWorkingDraft, parsed.ExternalSessionId, parsed.ExternalMessageId, parsed.Context);
        var hasOutbound = channel.ChannelType == ChannelType.Chatwoot
            ? !string.IsNullOrWhiteSpace(channel.ChatwootConfig.BaseUrl)
            : !string.IsNullOrWhiteSpace(channel.GenericConfig.ReplyUrlTemplate);

        if (allowAsyncQueue && sendOutboundReply && hasOutbound)
        {
            await dispatcher.EnqueueAsync(
                new BackgroundChannelJob(channel.Id, channel.WorkflowId, channel.UseWorkingDraft, chatReq,
                    new ChannelReplyPayload(string.Empty, Guid.Empty, parsed.ExternalSessionId!, null, parsed.Context)),
                ct);
            return new WebhookHandleResult("queued", null, null, parsed.ExternalSessionId, parsed.ExternalMessageId, null, null, false);
        }

        var workflow = await store.GetWorkflowAsync(channel.WorkflowId, ct)
            ?? throw new KeyNotFoundException($"Target workflow '{channel.WorkflowId}' not found.");

        var response = await chatUseCase.RunSandboxAsync(workflow.Id, chatReq with { UseLiveRelease = !channel.UseWorkingDraft }, ct);
        if (response.Deduplicated)
            return new WebhookHandleResult("deduplicated", "Duplicate externalMessageId; skipped duplicate reply.",
                response.SessionId, parsed.ExternalSessionId, parsed.ExternalMessageId, response.Text, response.FinalAgentName, false);

        var dispatched = false;
        if (sendOutboundReply && hasOutbound && !string.IsNullOrWhiteSpace(response.Text))
        {
            var auth = AuthConfigHelper.Unprotect(protector, channel.EncryptedAuthConfig);
            var (ok, err) = await replySender.SendReplyAsync(channel, auth,
                new ChannelReplyPayload(response.Text, response.SessionId, parsed.ExternalSessionId!, response.FinalAgentName, parsed.Context), ct);
            if (!ok) throw new InvalidOperationException($"Workflow responded, but outbound channel reply failed: {err}");
            dispatched = true;
        }

        return new WebhookHandleResult("replied", null, response.SessionId, parsed.ExternalSessionId, parsed.ExternalMessageId, response.Text, response.FinalAgentName, dispatched);
    }

    private void VerifyInboundSecret(ChannelConnection channel, string? providedSecret)
    {
        if (string.IsNullOrWhiteSpace(channel.EncryptedInboundSecret)) return;
        if (string.IsNullOrWhiteSpace(providedSecret)) throw new UnauthorizedAccessException("Missing channel webhook secret.");

        var expected = protector.Unprotect(channel.EncryptedInboundSecret);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(providedSecret.Trim())))
            throw new UnauthorizedAccessException("Invalid channel webhook secret.");
    }

    private static ParsedMessage ParseChatwoot(ChannelConnection channel, JsonElement root)
    {
        var cfg = channel.ChatwootConfig;
        var evt = ReadPath(root, "event");
        if (!string.IsNullOrWhiteSpace(evt) && !evt.Equals("message_created", StringComparison.OrdinalIgnoreCase))
            return ParsedMessage.Ignore($"Ignored Chatwoot event '{evt}'.");

        if (cfg.IgnoreNonIncoming)
        {
            if (root.TryGetProperty("private", out var priv) && priv.ValueKind == JsonValueKind.True)
                return ParsedMessage.Ignore("Ignored private note.");

            var msgType = ReadPath(root, "message_type");
            if (!string.Equals(msgType, "incoming", StringComparison.OrdinalIgnoreCase) && msgType != "0")
                return ParsedMessage.Ignore($"Ignored non-incoming message_type '{msgType}'.");

            var senderType = ReadPath(root, "sender.type");
            if (string.Equals(senderType, "agent_bot", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(senderType, "user", StringComparison.OrdinalIgnoreCase))
                return ParsedMessage.Ignore($"Ignored message from sender.type '{senderType}'.");
        }

        if (cfg.OnlyWhenStatuses.Count > 0)
        {
            var status = ReadPath(root, "conversation.status");
            if (!string.IsNullOrWhiteSpace(status) && !cfg.OnlyWhenStatuses.Any(s => string.Equals(s.Trim(), status, StringComparison.OrdinalIgnoreCase)))
                return ParsedMessage.Ignore($"Conversation status '{status}' is outside OnlyWhenStatuses filter.");
        }

        var content = ReadPath(root, "content")?.Trim();
        if (string.IsNullOrWhiteSpace(content)) return ParsedMessage.Ignore("Message content is empty.");

        var convId = ReadPath(root, "conversation.id")
            ?? throw new DomainValidationException("Chatwoot payload missing 'conversation.id'.");

        var ctx = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["channel"] = "chatwoot", ["conversationId"] = convId };
        AddIfPresent(ctx, "accountId", ReadPath(root, "account.id") ?? cfg.AccountId?.ToString(CultureInfo.InvariantCulture));
        AddIfPresent(ctx, "inboxId", ReadPath(root, "inbox.id") ?? ReadPath(root, "conversation.inbox_id"));
        AddIfPresent(ctx, "customerName", ReadPath(root, "sender.name") ?? ReadPath(root, "conversation.meta.sender.name"));
        AddIfPresent(ctx, "customerEmail", ReadPath(root, "sender.email") ?? ReadPath(root, "conversation.meta.sender.email"));
        AddIfPresent(ctx, "customerPhone", ReadPath(root, "sender.phone_number") ?? ReadPath(root, "conversation.meta.sender.phone_number"));

        var msgId = ReadPath(root, "id");
        return ParsedMessage.Accept(content, $"chatwoot:{convId}", string.IsNullOrWhiteSpace(msgId) ? null : $"chatwoot:{msgId}", ctx);
    }

    private static ParsedMessage ParseGeneric(ChannelConnection channel, JsonElement root)
    {
        var cfg = channel.GenericConfig;
        if (!string.IsNullOrWhiteSpace(cfg.EventFilterPath) && !string.IsNullOrWhiteSpace(cfg.EventFilterValue))
        {
            var actual = ReadPath(root, cfg.EventFilterPath);
            if (!string.Equals(actual, cfg.EventFilterValue, StringComparison.OrdinalIgnoreCase))
                return ParsedMessage.Ignore($"Event filter mismatch on '{cfg.EventFilterPath}' (expected '{cfg.EventFilterValue}', got '{actual ?? "null"}').");
        }

        var message = ReadPath(root, cfg.MessagePath)?.Trim();
        if (string.IsNullOrWhiteSpace(message)) return ParsedMessage.Ignore($"Message path '{cfg.MessagePath}' resolved to empty.");

        var rawSession = ReadPath(root, cfg.SessionIdPath);
        var rawMsgId = ReadPath(root, cfg.MessageIdPath);
        var ctx = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["channel"] = channel.Slug };
        AddIfPresent(ctx, "rawSessionId", rawSession);

        foreach (var m in cfg.ContextMappings.Where(m => !string.IsNullOrWhiteSpace(m.Key) && !string.IsNullOrWhiteSpace(m.Value)))
            AddIfPresent(ctx, m.Key.Trim(), ReadPath(root, m.Value.Trim()));

        return ParsedMessage.Accept(
            message,
            string.IsNullOrWhiteSpace(rawSession) ? $"{channel.Slug}:default" : $"{channel.Slug}:{rawSession}",
            string.IsNullOrWhiteSpace(rawMsgId) ? null : $"{channel.Slug}:{rawMsgId}",
            ctx);
    }

    private static void AddIfPresent(Dictionary<string, string> dict, string key, string? val)
    {
        if (!string.IsNullOrWhiteSpace(val)) dict[key] = val;
    }

    private static string? ReadPath(JsonElement root, string? dotPath)
    {
        if (string.IsNullOrWhiteSpace(dotPath)) return null;
        var cur = root;
        foreach (var seg in dotPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (cur.ValueKind == JsonValueKind.Object && cur.TryGetProperty(seg, out var prop)) cur = prop;
            else if (cur.ValueKind == JsonValueKind.Array && int.TryParse(seg, out var i) && i >= 0 && i < cur.GetArrayLength()) cur = cur[i];
            else return null;
        }
        return cur.ValueKind switch
        {
            JsonValueKind.String => cur.GetString(),
            JsonValueKind.Number => cur.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private void ApplyRequest(ChannelConnection target, UpsertChannelRequest req, bool isNew)
    {
        target.Name = req.Name.Trim();
        target.Slug = req.Slug.Trim().ToLowerInvariant();
        target.Description = req.Description.Trim();
        target.ChannelType = req.ChannelType;
        target.WorkflowId = req.WorkflowId;
        target.UseWorkingDraft = req.UseWorkingDraft;
        target.Enabled = req.Enabled;
        target.AsyncProcessing = req.AsyncProcessing;
        target.AuthType = req.AuthType;
        target.ChatwootConfig = req.ChatwootConfig ?? new ChatwootChannelConfig();
        target.GenericConfig = req.GenericConfig ?? new GenericWebhookChannelConfig();
        target.UpdatedAtUtc = DateTimeOffset.UtcNow;

        if (!isNew && req.ClearInboundSecret) { target.EncryptedInboundSecret = null; target.InboundSecretMask = null; }
        else if (!string.IsNullOrWhiteSpace(req.InboundSecret)) { target.EncryptedInboundSecret = protector.Protect(req.InboundSecret.Trim()); target.InboundSecretMask = protector.Mask(req.InboundSecret.Trim()); }

        if (req.AuthType == ToolAuthType.None || (!isNew && req.ClearAuthSecret)) { target.EncryptedAuthConfig = null; target.AuthMask = null; }
        else if (AuthConfigHelper.HasAnySecretValue(req.AuthConfig))
        {
            var (enc, mask) = AuthConfigHelper.Protect(protector, req.AuthType, req.AuthConfig);
            target.EncryptedAuthConfig = enc;
            target.AuthMask = mask;
        }
    }

    private static ChannelDto ToDto(ChannelConnection c) => new(
        c.Id, c.Name, c.Slug, c.Description, c.ChannelType, c.WorkflowId, c.UseWorkingDraft, c.Enabled, c.AsyncProcessing,
        c.InboundSecretMask, !string.IsNullOrWhiteSpace(c.EncryptedInboundSecret),
        c.AuthType, c.AuthMask, !string.IsNullOrWhiteSpace(c.EncryptedAuthConfig),
        c.ChatwootConfig, c.GenericConfig, c.CreatedAtUtc, c.UpdatedAtUtc);

    private sealed record ParsedMessage(string? IgnoreReason, string? MessageText, string? ExternalSessionId, string? ExternalMessageId, Dictionary<string, string> Context)
    {
        public static ParsedMessage Ignore(string reason) => new(reason, null, null, null, []);
        public static ParsedMessage Accept(string text, string extSession, string? extMsg, Dictionary<string, string> ctx) => new(null, text, extSession, extMsg, ctx);
    }
}
