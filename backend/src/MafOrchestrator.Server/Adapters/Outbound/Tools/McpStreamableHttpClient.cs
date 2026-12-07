using System.Text.Json;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Server.Adapters.Outbound.Security;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;

namespace MafOrchestrator.Server.Adapters.Outbound.Tools;

public sealed class McpStreamableHttpClient(
    IHttpClientFactory httpClientFactory,
    IOptions<SecurityOptions> securityOptions) : IMcpClientService
{
    public const string HttpClientName = "McpStreamableHttp";

    public async Task<McpDiscoveryResult> DiscoverToolsAsync(
        string endpointUrl,
        ToolAuthType authType,
        AuthConfigPayload? decryptedAuth,
        CancellationToken ct = default)
    {
        try
        {
            await using var client = await ConnectAsync(endpointUrl, authType, decryptedAuth, ct);
            var tools = await client.ListToolsAsync(cancellationToken: ct);
            var descriptors = tools.Take(200).Select(t => new McpToolDescriptor
            {
                Name = t.Name,
                Description = t.Description ?? string.Empty,
                InputSchemaJson = t.JsonSchema.ValueKind == JsonValueKind.Undefined
                    ? """{"type":"object","properties":{}}"""
                    : t.JsonSchema.GetRawText(),
                Enabled = true
            }).ToList();

            return new McpDiscoveryResult(true, descriptors, null);
        }
        catch (Exception ex)
        {
            return new McpDiscoveryResult(false, [], ex.Message);
        }
    }

    public async Task<string> CallToolAsync(
        string endpointUrl,
        ToolAuthType authType,
        AuthConfigPayload? decryptedAuth,
        string toolName,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken ct = default)
    {
        await using var client = await ConnectAsync(endpointUrl, authType, decryptedAuth, ct);
        var result = await client.CallToolAsync(toolName, arguments, cancellationToken: ct);
        return JsonSerializer.Serialize(result);
    }

    private async Task<McpClient> ConnectAsync(
        string endpointUrl,
        ToolAuthType authType,
        AuthConfigPayload? decryptedAuth,
        CancellationToken ct)
    {
        var endpoint = HttpTemplateHelper.ApplyQueryAuth(new Uri(endpointUrl), authType, decryptedAuth);
        await HttpTemplateHelper.EnsureTargetAllowedAsync(endpoint, securityOptions.Value.AllowPrivateNetworkTargets, ct);

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = endpoint,
                TransportMode = HttpTransportMode.StreamableHttp,
                EnableStandaloneGetStream = false,
                AdditionalHeaders = HttpTemplateHelper.BuildAuthHeaders(authType, decryptedAuth)
            },
            httpClientFactory.CreateClient(HttpClientName),
            ownsHttpClient: false);

        return await McpClient.CreateAsync(
            transport,
            new McpClientOptions
            {
                ClientInfo = new() { Name = "maf-agent-orchestrator", Version = "1.0.0" }
            },
            cancellationToken: ct);
    }
}

public sealed class McpRemoteAIFunction(
    string exposedFunctionName,
    McpServerDefinition server,
    McpToolDescriptor descriptor,
    AuthConfigPayload? decryptedAuth,
    IMcpClientService mcpClient) : AIFunction
{
    private readonly JsonElement _schema = JsonSchemaBuilder.ParseOrDefault(descriptor.InputSchemaJson);

    public override string Name => exposedFunctionName;
    public override string Description => string.IsNullOrWhiteSpace(descriptor.Description)
        ? $"MCP tool '{descriptor.Name}' from server '{server.Name}'."
        : descriptor.Description;
    public override JsonElement JsonSchema => _schema;

    protected override async ValueTask<object?> InvokeCoreAsync(
        AIFunctionArguments arguments,
        CancellationToken cancellationToken)
    {
        var dict = arguments.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        return await mcpClient.CallToolAsync(
            server.EndpointUrl,
            server.AuthType,
            decryptedAuth,
            descriptor.Name,
            dict,
            cancellationToken);
    }
}
