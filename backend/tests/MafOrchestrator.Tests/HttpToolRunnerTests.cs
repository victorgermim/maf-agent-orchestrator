using System.Net;
using System.Text;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Server.Adapters.Outbound.Security;
using MafOrchestrator.Server.Adapters.Outbound.Tools;
using Microsoft.Extensions.Options;
using Xunit;

namespace MafOrchestrator.Tests;

public sealed class HttpToolRunnerTests
{
    [Fact]
    public async Task Executes_Post_With_Path_Query_Headers_BodyTemplate_And_Bearer_Auth()
    {
        HttpRequestMessage? captured = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            captured = req;
            capturedBody = req.Content is not null ? await req.Content.ReadAsStringAsync(ct) : null;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ok":true,"id":42}""", Encoding.UTF8, "application/json")
            };
        });

        var runner = new HttpToolRunner(
            new SingleHandlerHttpClientFactory(handler),
            Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));

        var tool = new HttpToolDefinition
        {
            Name = "create_ticket",
            Description = "Create support ticket",
            Method = HttpToolMethod.POST,
            UrlTemplate = "https://api.example.com/orgs/{{orgId}}/tickets",
            QueryParams = [new KeyValueEntry { Key = "priority", Value = "{{priority}}" }],
            Headers = [new KeyValueEntry { Key = "X-Trace", Value = "{{traceId}}" }],
            BodyTemplate = """{"title":"{{title}}","count":{{count}}}""",
            AuthType = ToolAuthType.Bearer,
            TimeoutSeconds = 10,
            MaxResponseBytes = 4096
        };

        var auth = new AuthConfigPayload("secret-jwt", null, null, null, null, null);
        var args = new Dictionary<string, object?>
        {
            ["orgId"] = "acme corp",
            ["priority"] = "high",
            ["traceId"] = "tr-99",
            ["title"] = "Login \"broken\"",
            ["count"] = 3
        };

        var result = await runner.ExecuteAsync(tool, auth, args, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(200, result.StatusCode);
        Assert.NotNull(captured);
        Assert.Equal("https://api.example.com/orgs/acme%20corp/tickets?priority=high", captured!.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer", captured.Headers.Authorization?.Scheme);
        Assert.Equal("secret-jwt", captured.Headers.Authorization?.Parameter);
        Assert.Equal("tr-99", captured.Headers.GetValues("X-Trace").Single());
        Assert.Equal("""{"title":"Login \u0022broken\u0022","count":3}""", capturedBody);
    }

    [Fact]
    public async Task Blocks_Private_Ip_Targets_When_AllowPrivateNetworkTargets_Is_False()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

        var runner = new HttpToolRunner(
            new SingleHandlerHttpClientFactory(handler),
            Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = false }));

        var tool = new HttpToolDefinition
        {
            Name = "local_probe",
            Description = "Local probe",
            Method = HttpToolMethod.GET,
            UrlTemplate = "http://127.0.0.1:8080/internal",
            TimeoutSeconds = 5,
            MaxResponseBytes = 4096
        };

        var result = await runner.ExecuteAsync(tool, null, new Dictionary<string, object?>(), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("disabled by security policy", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Truncates_Response_Exceeding_MaxResponseBytes()
    {
        var large = new string('x', 5000);
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(large, Encoding.UTF8, "text/plain")
            }));

        var runner = new HttpToolRunner(
            new SingleHandlerHttpClientFactory(handler),
            Options.Create(new SecurityOptions { AllowPrivateNetworkTargets = true }));

        var tool = new HttpToolDefinition
        {
            Name = "big_payload",
            Description = "Big",
            Method = HttpToolMethod.GET,
            UrlTemplate = "https://api.example.com/big",
            TimeoutSeconds = 5,
            MaxResponseBytes = 1024
        };

        var result = await runner.ExecuteAsync(tool, null, new Dictionary<string, object?>(), TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.True(result.Truncated);
        Assert.Equal(1024, result.Body.Length);
    }
}

internal sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => handler(request, cancellationToken);
}

internal sealed class SingleHandlerHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}
