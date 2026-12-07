using System.Net;
using System.Text;
using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Server.Adapters.Outbound.Security;
using MafOrchestrator.Server.Adapters.Outbound.Tools;
using Microsoft.Extensions.Options;
using Xunit;

namespace MafOrchestrator.Tests;

public sealed class McpStreamableHttpClientTests
{
    [Fact]
    public async Task Discovers_Paginated_Tools_And_Calls_Tool_Over_Streamable_Http_Json_And_Sse()
    {
        var seenMethods = new List<string>();
        var seenSessionIds = new List<string?>();
        string? seenAuth = null;

        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            seenAuth ??= req.Headers.Authorization?.ToString();
            seenSessionIds.Add(req.Headers.TryGetValues("Mcp-Session-Id", out var vals) ? vals.FirstOrDefault() : null);

            var raw = await req.Content!.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            var method = doc.RootElement.GetProperty("method").GetString()!;
            var idRaw = doc.RootElement.TryGetProperty("id", out var idEl) ? idEl.GetRawText() : "null";
            seenMethods.Add(method);

            if (method == "initialize")
            {
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"jsonrpc":"2.0","id":__ID__,"result":{"protocolVersion":"2025-03-26","capabilities":{},"serverInfo":{"name":"stub-mcp","version":"1.0.0"}}}""".Replace("__ID__", idRaw),
                        Encoding.UTF8,
                        "application/json")
                };
                resp.Headers.Add("Mcp-Session-Id", "sess-123");
                return resp;
            }

            if (method == "notifications/initialized")
            {
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }

            if (method == "tools/list")
            {
                var hasCursor = doc.RootElement.TryGetProperty("params", out var p) &&
                                p.ValueKind == JsonValueKind.Object &&
                                p.TryGetProperty("cursor", out var cursorEl) &&
                                cursorEl.ValueKind == JsonValueKind.String;
                if (!hasCursor)
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            """{"jsonrpc":"2.0","id":__ID__,"result":{"tools":[{"name":"search_docs","description":"Search documentation","inputSchema":{"type":"object","properties":{"q":{"type":"string"}}}}],"nextCursor":"page-2"}}""".Replace("__ID__", idRaw),
                            Encoding.UTF8,
                            "application/json")
                    };
                }

                var sse = $"event: message\ndata: {{\"jsonrpc\":\"2.0\",\"id\":{idRaw},\"result\":{{\"tools\":[{{\"name\":\"get_status\",\"description\":\"Get system status\",\"inputSchema\":{{\"type\":\"object\",\"properties\":{{}}}}}}]}}}}\n\n";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(sse, Encoding.UTF8, "text/event-stream")
                };
            }

            if (method == "tools/call")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"jsonrpc":"2.0","id":__ID__,"result":{"content":[{"type":"text","text":"All systems operational"}]}}""".Replace("__ID__", idRaw),
                        Encoding.UTF8,
                        "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        });

        var client = new McpStreamableHttpClient(
            new SingleHandlerHttpClientFactory(handler),
            Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));

        var ct = TestContext.Current.CancellationToken;
        var auth = new AuthConfigPayload("mcp-token-xyz", null, null, null, null, null);
        var discovery = await client.DiscoverToolsAsync("https://mcp.example.com/mcp", ToolAuthType.Bearer, auth, ct);

        Assert.True(discovery.Success);
        Assert.Equal(2, discovery.Tools.Count);
        Assert.Equal("search_docs", discovery.Tools[0].Name);
        Assert.Equal("get_status", discovery.Tools[1].Name);
        Assert.Equal("Bearer mcp-token-xyz", seenAuth);
        Assert.Contains("sess-123", seenSessionIds);

        var callResult = await client.CallToolAsync(
            "https://mcp.example.com/mcp",
            ToolAuthType.Bearer,
            auth,
            "get_status",
            new Dictionary<string, object?>(),
            ct);

        Assert.Contains("All systems operational", callResult);
        Assert.Contains("tools/call", seenMethods);
    }
}
