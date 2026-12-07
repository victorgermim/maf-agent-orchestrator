using System.ClientModel;
using Azure.AI.OpenAI;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Outbound;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace MafOrchestrator.Server.Adapters.Outbound.Maf;

public sealed class DefaultLlmOptions
{
    public const string SectionName = "DefaultLlm";

    public string Provider { get; set; } = "OpenAI";
    public string? BaseUrl { get; set; }
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gpt-4o-mini";
}

public class ChatClientFactory(
    ISecretProtector protector,
    IOptions<DefaultLlmOptions> defaultOptions)
{
    public virtual (IChatClient Client, string Model) CreateForAgent(
        AgentDefinition agent,
        WorkflowExecutionSnapshot snapshot,
        IReadOnlyDictionary<Guid, LlmProviderProfile> providersById,
        LlmProviderProfile? fallbackProvider)
    {
        LlmProviderProfile? profile = null;
        if (agent.ProviderId.HasValue && providersById.TryGetValue(agent.ProviderId.Value, out var agentProvider))
        {
            profile = agentProvider;
        }
        else if (snapshot.DefaultProviderId.HasValue && providersById.TryGetValue(snapshot.DefaultProviderId.Value, out var wfProvider))
        {
            profile = wfProvider;
        }
        else
        {
            profile = fallbackProvider;
        }

        if (profile is not null)
        {
            var apiKey = string.IsNullOrWhiteSpace(profile.EncryptedApiKey)
                ? null
                : protector.Unprotect(profile.EncryptedApiKey);

            var model = !string.IsNullOrWhiteSpace(agent.ModelOverride)
                ? agent.ModelOverride.Trim()
                : !string.IsNullOrWhiteSpace(snapshot.DefaultModel)
                    ? snapshot.DefaultModel.Trim()
                    : profile.DefaultModel;

            return (CreateFromProfile(profile, apiKey, model), model);
        }

        var envOpts = defaultOptions.Value;
        if (string.IsNullOrWhiteSpace(envOpts.ApiKey) && string.IsNullOrWhiteSpace(envOpts.BaseUrl))
        {
            throw new InvalidOperationException(
                "No LLM provider is configured. Add an LLM Provider in the UI or configure DefaultLlm__ApiKey / DefaultLlm__BaseUrl.");
        }

        var providerType = Enum.TryParse<LlmProviderType>(envOpts.Provider, ignoreCase: true, out var parsed)
            ? parsed
            : LlmProviderType.OpenAI;

        var envModel = !string.IsNullOrWhiteSpace(agent.ModelOverride)
            ? agent.ModelOverride.Trim()
            : !string.IsNullOrWhiteSpace(snapshot.DefaultModel)
                ? snapshot.DefaultModel.Trim()
                : envOpts.Model;

        var synthetic = new LlmProviderProfile
        {
            Id = Guid.Empty,
            Name = "Environment Default",
            ProviderType = providerType,
            BaseUrl = envOpts.BaseUrl,
            DefaultModel = envModel
        };

        return (CreateFromProfile(synthetic, envOpts.ApiKey, envModel), envModel);
    }

    public static IChatClient CreateFromProfile(LlmProviderProfile profile, string? apiKey, string model)
    {
        switch (profile.ProviderType)
        {
            case LlmProviderType.AzureOpenAI:
            {
                if (string.IsNullOrWhiteSpace(profile.BaseUrl))
                {
                    throw new InvalidOperationException($"Azure OpenAI provider '{profile.Name}' requires a BaseUrl.");
                }
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    throw new InvalidOperationException($"Azure OpenAI provider '{profile.Name}' requires an API key.");
                }

                var azureClient = new AzureOpenAIClient(new Uri(profile.BaseUrl), new ApiKeyCredential(apiKey));
                return azureClient.GetChatClient(model).AsIChatClient();
            }

            case LlmProviderType.OpenAICompatible:
            {
                if (string.IsNullOrWhiteSpace(profile.BaseUrl))
                {
                    throw new InvalidOperationException($"OpenAI-compatible provider '{profile.Name}' requires a BaseUrl.");
                }

                var effectiveKey = string.IsNullOrWhiteSpace(apiKey) ? "local-no-key" : apiKey;
                var opts = new OpenAIClientOptions { Endpoint = new Uri(profile.BaseUrl) };
                var openAiClient = new OpenAIClient(new ApiKeyCredential(effectiveKey), opts);
                return openAiClient.GetChatClient(model).AsIChatClient();
            }

            case LlmProviderType.OpenAI:
            default:
            {
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    throw new InvalidOperationException($"OpenAI provider '{profile.Name}' requires an API key.");
                }

                if (!string.IsNullOrWhiteSpace(profile.BaseUrl))
                {
                    var opts = new OpenAIClientOptions { Endpoint = new Uri(profile.BaseUrl) };
                    return new OpenAIClient(new ApiKeyCredential(apiKey), opts).GetChatClient(model).AsIChatClient();
                }

                return new OpenAIClient(new ApiKeyCredential(apiKey)).GetChatClient(model).AsIChatClient();
            }
        }
    }
}

public sealed class LlmConnectionTester : ILlmConnectionTester
{
    public async Task<LlmConnectionTestResult> TestAsync(
        LlmProviderProfile provider,
        string? decryptedApiKey,
        CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var client = ChatClientFactory.CreateFromProfile(provider, decryptedApiKey, provider.DefaultModel);
            var response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "Reply with the single word: OK")],
                new ChatOptions { MaxOutputTokens = 16, Temperature = 0f },
                ct);
            sw.Stop();

            return new LlmConnectionTestResult(
                true,
                sw.ElapsedMilliseconds,
                response.ModelId ?? provider.DefaultModel,
                response.Text?.Trim(),
                null);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new LlmConnectionTestResult(false, sw.ElapsedMilliseconds, null, null, ex.Message);
        }
    }
}
