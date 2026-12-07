using System.Threading.Channels;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Ports.Contracts;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;
using MafOrchestrator.Core.UseCases;

namespace MafOrchestrator.Server.Adapters.Outbound.Channels;

public sealed class BackgroundChannelDispatcher(
    IServiceScopeFactory scopeFactory,
    ILogger<BackgroundChannelDispatcher> logger) : BackgroundService, IBackgroundChannelDispatcher
{
    private readonly Channel<BackgroundChannelJob> _queue = Channel.CreateBounded<BackgroundChannelJob>(
        new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.Wait
        });

    public ValueTask EnqueueAsync(BackgroundChannelJob job, CancellationToken ct = default)
        => _queue.Writer.WriteAsync(job, ct);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IOrchestratorStore>();
                var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
                var chatUseCase = scope.ServiceProvider.GetRequiredService<IChatOrchestrationUseCase>();
                var replySender = scope.ServiceProvider.GetRequiredService<IChannelReplySender>();

                var channel = await store.GetChannelAsync(job.ChannelId, stoppingToken);
                if (channel is null || !channel.Enabled)
                {
                    continue;
                }

                var auth = AuthConfigHelper.Unprotect(protector, channel.EncryptedAuthConfig);

                try
                {
                    var response = await chatUseCase.RunSandboxAsync(
                        job.WorkflowId,
                        job.ChatRequest with { UseLiveRelease = !job.UseWorkingDraft },
                        stoppingToken);

                    if (response.Deduplicated || string.IsNullOrWhiteSpace(response.Text))
                    {
                        continue;
                    }

                    var replyPayload = job.BaseReplyMeta with
                    {
                        Text = response.Text,
                        SessionId = response.SessionId,
                        AgentName = response.FinalAgentName
                    };

                    var (ok, err) = await replySender.SendReplyAsync(channel, auth, replyPayload, stoppingToken);
                    if (!ok)
                    {
                        logger.LogWarning(
                            "Failed to dispatch reply for channel {ChannelSlug}: {Error}",
                            channel.Slug,
                            err);
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Background channel job failed for channel {ChannelSlug}", channel.Slug);
                    if (channel.ChannelType == ChannelType.Chatwoot && channel.ChatwootConfig.SendPrivateNoteOnError)
                    {
                        var note = job.BaseReplyMeta with
                        {
                            Text = $"[MAF Orchestrator Error] {ex.Message}",
                            IsErrorNote = true
                        };
                        await replySender.SendReplyAsync(channel, auth, note, stoppingToken);
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Unhandled error processing background channel job {ChannelId}", job.ChannelId);
            }
        }
    }
}
