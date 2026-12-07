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

namespace MafOrchestrator.Server.Composition;

public static class HexagonalCompositionExtensions
{
    public static IServiceCollection AddHexagonalOrchestrator(
        this IServiceCollection services,
        IConfiguration configuration,
        bool configureNpgsql = true)
    {
        services.Configure<SecurityOptions>(configuration.GetSection(SecurityOptions.SectionName));
        services.Configure<DefaultLlmOptions>(configuration.GetSection(DefaultLlmOptions.SectionName));

        if (configureNpgsql)
        {
            var connectionString = configuration.GetConnectionString("Default")
                ?? "Host=localhost;Port=5432;Database=maf_orchestrator;Username=orchestrator;Password=orchestrator_dev";

            services.AddDbContext<OrchestratorDbContext>(opts =>
                opts.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsAssembly(typeof(OrchestratorDbContext).Assembly.FullName)));
        }

        services.AddHttpClient(HttpToolRunner.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false
            });

        services.AddHttpClient(McpStreamableHttpClient.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false
        });

        services.AddHttpClient(HttpChannelReplySender.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false
        });

        // Driven (Outbound) Adapters
        services.AddSingleton<ISecretProtector, AesSecretProtector>();
        services.AddSingleton<ISessionLockManager, InMemorySessionLockManager>();
        services.AddSingleton<IBuiltInToolCatalog, BuiltInToolCatalog>();
        services.AddSingleton<ChatClientFactory>();
        services.AddSingleton<ILlmConnectionTester, LlmConnectionTester>();
        services.AddScoped<IHttpToolRunner, HttpToolRunner>();
        services.AddScoped<IMcpClientService, McpStreamableHttpClient>();
        services.AddScoped<IChannelReplySender, HttpChannelReplySender>();
        services.AddSingleton<BackgroundChannelDispatcher>();
        services.AddSingleton<IBackgroundChannelDispatcher>(sp => sp.GetRequiredService<BackgroundChannelDispatcher>());
        services.AddHostedService(sp => sp.GetRequiredService<BackgroundChannelDispatcher>());
        services.AddScoped<IOrchestratorStore, PostgresOrchestratorStore>();
        services.AddScoped<MafAgentFactory>();
        services.AddScoped<IAgentWorkflowExecutor, MafWorkflowExecutor>();
        services.AddScoped<StarterDataSeeder>();

        // Driving (Inbound) Port Use Cases
        services.AddScoped<IProviderUseCase, ProviderUseCase>();
        services.AddScoped<IHttpToolUseCase, HttpToolUseCase>();
        services.AddScoped<IMcpServerUseCase, McpServerUseCase>();
        services.AddScoped<IWorkflowUseCase, WorkflowUseCase>();
        services.AddScoped<IChatOrchestrationUseCase, ChatOrchestrationUseCase>();
        services.AddScoped<IChannelUseCase, ChannelUseCase>();

        return services;
    }
}
