using System.Text;
using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Server.Adapters.Outbound.Security;
using MafOrchestrator.Server.Adapters.Outbound.Tools;
using Microsoft.Extensions.Options;

namespace MafOrchestrator.Server.Adapters.Outbound.Channels;

public sealed class HttpChannelReplySender(
    IHttpClientFactory httpClientFactory,
    IOptions<SecurityOptions> securityOptions) : IChannelReplySender
{
    public const string HttpClientName = "ChannelOutbound";

    public async Task<(bool Success, string? Error)> SendReplyAsync(
        ChannelConnection channel,
        AuthConfigPayload? decryptedAuth,
        ChannelReplyPayload reply,
        CancellationToken ct = default)
    {
        try
        {
            return channel.ChannelType == ChannelType.Chatwoot
                ? await SendChatwootAsync(channel, decryptedAuth, reply, ct)
                : await SendGenericAsync(channel, decryptedAuth, reply, ct);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private async Task<(bool Success, string? Error)> SendChatwootAsync(
        ChannelConnection channel,
        AuthConfigPayload? decryptedAuth,
        ChannelReplyPayload reply,
        CancellationToken ct)
    {
        var accountId = reply.Context.GetValueOrDefault("accountId") ?? channel.ChatwootConfig.AccountId?.ToString();
        var conversationId = reply.Context.GetValueOrDefault("conversationId");

        if (string.IsNullOrWhiteSpace(accountId))
            return (false, "Chatwoot AccountId is missing in both webhook payload and channel config.");
        if (string.IsNullOrWhiteSpace(conversationId))
            return (false, "Chatwoot conversationId is missing in context.");

        var url = $"{channel.ChatwootConfig.BaseUrl.TrimEnd('/')}/api/v1/accounts/{Uri.EscapeDataString(accountId)}/conversations/{Uri.EscapeDataString(conversationId)}/messages";
        var bodyJson = JsonSerializer.Serialize(new
        {
            content = reply.Text,
            message_type = "outgoing",
            @private = reply.IsErrorNote
        });

        return await DispatchAsync(HttpMethod.Post, url, [], bodyJson, channel.AuthType, decryptedAuth, "Chatwoot API", ct);
    }

    private async Task<(bool Success, string? Error)> SendGenericAsync(
        ChannelConnection channel,
        AuthConfigPayload? decryptedAuth,
        ChannelReplyPayload reply,
        CancellationToken ct)
    {
        var cfg = channel.GenericConfig;
        if (string.IsNullOrWhiteSpace(cfg.ReplyUrlTemplate)) return (true, null);

        var vars = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in reply.Context) vars[kv.Key] = kv.Value;
        vars["sessionId"] = reply.SessionId.ToString();
        vars["externalSessionId"] = reply.ExternalSessionId;
        vars["reply"] = reply.Text;
        vars["agentName"] = reply.AgentName ?? string.Empty;

        var url = HttpTemplateHelper.SubstituteText(cfg.ReplyUrlTemplate, vars, urlEncodeValues: true);
        var method = HttpTemplateHelper.ToHttpMethod(cfg.ReplyMethod);
        var headers = cfg.ReplyHeaders
            .Where(x => !string.IsNullOrWhiteSpace(x.Key))
            .Select(x => new KeyValueEntry
            {
                Key = x.Key.Trim(),
                Value = HttpTemplateHelper.SubstituteText(x.Value, vars, urlEncodeValues: false)
            });

        string? bodyJson = null;
        if (method != HttpMethod.Get && method != HttpMethod.Delete)
        {
            bodyJson = string.IsNullOrWhiteSpace(cfg.ReplyBodyTemplate)
                ? JsonSerializer.Serialize(new
                {
                    sessionId = reply.SessionId,
                    externalSessionId = reply.ExternalSessionId,
                    reply = reply.Text,
                    agentName = reply.AgentName,
                    context = reply.Context
                })
                : HttpTemplateHelper.SubstituteJsonBody(cfg.ReplyBodyTemplate, vars);
        }

        return await DispatchAsync(method, url, headers, bodyJson, channel.AuthType, decryptedAuth, "Channel callback", ct);
    }

    private async Task<(bool Success, string? Error)> DispatchAsync(
        HttpMethod method,
        string url,
        IEnumerable<KeyValueEntry> headers,
        string? bodyJson,
        ToolAuthType authType,
        AuthConfigPayload? decryptedAuth,
        string label,
        CancellationToken ct)
    {
        var uriBuilder = new UriBuilder(url);
        using var request = new HttpRequestMessage(method, uriBuilder.Uri);
        HttpTemplateHelper.ApplyAuthHeadersAndQuery(request, uriBuilder, authType, decryptedAuth);
        request.RequestUri = uriBuilder.Uri;

        await HttpTemplateHelper.EnsureTargetAllowedAsync(request.RequestUri, securityOptions.Value.AllowPrivateNetworkTargets, ct);

        foreach (var h in headers)
        {
            request.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }

        if (bodyJson is not null)
        {
            request.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var errBody = await response.Content.ReadAsStringAsync(ct);
            return (false, $"{label} returned HTTP {(int)response.StatusCode}: {errBody}");
        }

        return (true, null);
    }
}
