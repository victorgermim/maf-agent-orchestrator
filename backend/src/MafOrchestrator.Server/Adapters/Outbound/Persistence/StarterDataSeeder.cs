using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Server.Adapters.Outbound.Maf;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MafOrchestrator.Server.Adapters.Outbound.Persistence;

public sealed class StarterDataSeeder(
    OrchestratorDbContext db,
    ISecretProtector protector,
    IOptions<DefaultLlmOptions> defaultLlm)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        if (!await db.Providers.AnyAsync(ct))
        {
            var opts = defaultLlm.Value;
            if (!string.IsNullOrWhiteSpace(opts.ApiKey) || !string.IsNullOrWhiteSpace(opts.BaseUrl))
            {
                var pType = Enum.TryParse<LlmProviderType>(opts.Provider, true, out var parsed) ? parsed : LlmProviderType.OpenAI;
                db.Providers.Add(new LlmProviderProfile
                {
                    Id = Guid.NewGuid(),
                    Name = "Default Provider (.env)",
                    ProviderType = pType,
                    BaseUrl = string.IsNullOrWhiteSpace(opts.BaseUrl) ? null : opts.BaseUrl.Trim(),
                    DefaultModel = string.IsNullOrWhiteSpace(opts.Model) ? "gpt-4o-mini" : opts.Model.Trim(),
                    EncryptedApiKey = string.IsNullOrWhiteSpace(opts.ApiKey) ? null : protector.Protect(opts.ApiKey.Trim()),
                    ApiKeyMask = string.IsNullOrWhiteSpace(opts.ApiKey) ? null : protector.Mask(opts.ApiKey.Trim()),
                    IsDefault = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                });
            }
        }

        if (await db.Workflows.AnyAsync(ct))
        {
            await db.SaveChangesAsync(ct);
            return;
        }

        var countryToolId = await db.HttpTools.Select(t => t.Id).FirstOrDefaultAsync(ct);
        if (countryToolId == Guid.Empty)
        {
            countryToolId = Guid.NewGuid();
            db.HttpTools.Add(new HttpToolDefinition
            {
                Id = countryToolId,
                Name = "lookup_country_info",
                DisplayName = "Lookup Country Info",
                Description = "Fetches public metadata (official name, capital city, region, income level, coordinates) for a country via the World Bank open API.",
                Method = HttpToolMethod.GET,
                UrlTemplate = "https://api.worldbank.org/v2/country/{{country_code}}",
                QueryParams = [new KeyValueEntry { Key = "format", Value = "json" }],
                Parameters = [new ToolParameterDefinition { Name = "country_code", Type = ParameterValueType.String, Description = "ISO 3166-1 alpha-2 or alpha-3 country code (e.g. BR, JP, USA).", Required = true }],
                AuthType = ToolAuthType.None,
                TimeoutSeconds = 15,
                MaxResponseBytes = 65536,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
        }

        db.Workflows.AddRange(
            new WorkflowDefinition
            {
                Id = Guid.NewGuid(),
                Name = "General Assistant",
                Slug = "general-assistant",
                Description = "Single-agent starter with built-in math/time tools and a live REST API lookup tool.",
                Mode = OrchestrationMode.Single,
                EntryAgentKey = "assistant",
                MaxHandoffs = 4,
                Agents =
                [
                    new AgentDefinition
                    {
                        Key = "assistant",
                        Name = "Assistant",
                        Description = "Helpful general-purpose assistant with real-time tools.",
                        SystemPrompt = "You are a helpful, concise assistant. Use your available tools whenever calculations, timestamps, UUIDs, or country info are needed.",
                        Order = 0,
                        Temperature = 0.2f,
                        HttpToolIds = [countryToolId],
                        BuiltInToolNames = ["current_datetime", "math_evaluator", "uuid_generator"]
                    }
                ],
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            },
            new WorkflowDefinition
            {
                Id = Guid.NewGuid(),
                Name = "Support Handoff Team",
                Slug = "support-handoff-team",
                Description = "Multi-agent MAF Handoff topology: a frontdesk router delegates to Technical or Account specialists.",
                Mode = OrchestrationMode.Handoff,
                EntryAgentKey = "frontdesk",
                MaxHandoffs = 6,
                Agents =
                [
                    new AgentDefinition
                    {
                        Key = "frontdesk",
                        Name = "Frontdesk",
                        Description = "Routes technical debugging to technical-specialist and billing/region questions to account-specialist.",
                        SystemPrompt = "You are the frontdesk router. Answer quick greetings or hand off technical questions to technical-specialist and account/regional questions to account-specialist.",
                        Order = 0,
                        Temperature = 0.2f,
                        BuiltInToolNames = ["current_datetime"]
                    },
                    new AgentDefinition
                    {
                        Key = "technical-specialist",
                        Name = "Technical Specialist",
                        Description = "Handles APIs, debugging, math/time diagnostics, and technical setup.",
                        SystemPrompt = "You are a senior technical specialist. Provide clear debugging steps and use math/time/UUID tools when helpful.",
                        Order = 1,
                        Temperature = 0.1f,
                        BuiltInToolNames = ["current_datetime", "math_evaluator", "uuid_generator"]
                    },
                    new AgentDefinition
                    {
                        Key = "account-specialist",
                        Name = "Account Specialist",
                        Description = "Handles account plans, country availability, and subscription questions.",
                        SystemPrompt = "You are an account specialist. Help with plan and regional questions clearly and politely.",
                        Order = 2,
                        Temperature = 0.1f,
                        HttpToolIds = [countryToolId]
                    }
                ],
                HandoffRoutes =
                [
                    new() { FromAgentKey = "frontdesk", ToAgentKey = "technical-specialist", Reason = "Technical, API, or debugging question." },
                    new() { FromAgentKey = "frontdesk", ToAgentKey = "account-specialist", Reason = "Account status, plans, or regional availability." },
                    new() { FromAgentKey = "technical-specialist", ToAgentKey = "frontdesk", Reason = "User switched topic away from technical support." },
                    new() { FromAgentKey = "account-specialist", ToAgentKey = "frontdesk", Reason = "User switched topic away from account questions." }
                ],
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });

        await db.SaveChangesAsync(ct);
    }
}
