using System.Text.Json;
using MafOrchestrator.Core.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MafOrchestrator.Server.Adapters.Outbound.Persistence;

public sealed class OrchestratorDbContext(DbContextOptions<OrchestratorDbContext> options) : DbContext(options)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public DbSet<LlmProviderProfile> Providers => Set<LlmProviderProfile>();
    public DbSet<HttpToolDefinition> HttpTools => Set<HttpToolDefinition>();
    public DbSet<McpServerDefinition> McpServers => Set<McpServerDefinition>();
    public DbSet<WorkflowDefinition> Workflows => Set<WorkflowDefinition>();
    public DbSet<WorkflowRelease> WorkflowReleases => Set<WorkflowRelease>();
    public DbSet<ConversationSession> ConversationSessions => Set<ConversationSession>();
    public DbSet<ConversationMessage> ConversationMessages => Set<ConversationMessage>();
    public DbSet<ChannelConnection> Channels => Set<ChannelConnection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isPostgres = Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;

        modelBuilder.Entity<LlmProviderProfile>(b =>
        {
            b.ToTable("llm_providers");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.ProviderType).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.BaseUrl).HasMaxLength(500);
            b.Property(x => x.DefaultModel).HasMaxLength(160).IsRequired();
            b.Property(x => x.ApiKeyMask).HasMaxLength(64);
        });

        modelBuilder.Entity<HttpToolDefinition>(b =>
        {
            b.ToTable("http_tools");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Name).IsUnique();
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            b.Property(x => x.Method).HasConversion<string>().HasMaxLength(16);
            b.Property(x => x.UrlTemplate).HasMaxLength(1500).IsRequired();
            b.Property(x => x.AuthType).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.AuthMask).HasMaxLength(120);
            ConfigureJsonProperty(b.Property(x => x.Parameters), isPostgres);
            ConfigureJsonProperty(b.Property(x => x.QueryParams), isPostgres);
            ConfigureJsonProperty(b.Property(x => x.Headers), isPostgres);
        });

        modelBuilder.Entity<McpServerDefinition>(b =>
        {
            b.ToTable("mcp_servers");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Slug).IsUnique();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.EndpointUrl).HasMaxLength(1500).IsRequired();
            b.Property(x => x.AuthType).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.AuthMask).HasMaxLength(120);
            ConfigureJsonProperty(b.Property(x => x.DiscoveredTools), isPostgres);
        });

        modelBuilder.Entity<WorkflowDefinition>(b =>
        {
            b.ToTable("workflows");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Slug).IsUnique();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.Mode).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.EntryAgentKey).HasMaxLength(64).IsRequired();
            b.Property(x => x.DefaultModel).HasMaxLength(160);
            b.Property(x => x.ApiKeyHash).HasMaxLength(128);
            b.Property(x => x.ApiKeyPrefix).HasMaxLength(32);
            ConfigureJsonProperty(b.Property(x => x.Agents), isPostgres);
            ConfigureJsonProperty(b.Property(x => x.HandoffRoutes), isPostgres);
        });

        modelBuilder.Entity<WorkflowRelease>(b =>
        {
            b.ToTable("workflow_releases");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.WorkflowId, x.VersionNumber }).IsUnique();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.SnapshotJson).IsRequired();
            if (isPostgres)
            {
                b.Property(x => x.SnapshotJson).HasColumnType("jsonb");
            }
            b.HasOne<WorkflowDefinition>()
                .WithMany()
                .HasForeignKey(x => x.WorkflowId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConversationSession>(b =>
        {
            b.ToTable("conversation_sessions");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.WorkflowId);
            b.HasIndex(x => new { x.WorkflowId, x.ExternalSessionId });
            b.Property(x => x.ExternalSessionId).HasMaxLength(200);
            b.Property(x => x.Title).HasMaxLength(120);
            b.HasMany(x => x.Messages)
                .WithOne()
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConversationMessage>(b =>
        {
            b.ToTable("conversation_messages");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.SessionId);
            b.HasIndex(x => new { x.SessionId, x.ExternalMessageId });
            b.Property(x => x.ExternalMessageId).HasMaxLength(200);
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.AgentKey).HasMaxLength(64);
            b.Property(x => x.AgentName).HasMaxLength(120);
            if (isPostgres)
            {
                b.Property(x => x.MetadataJson).HasColumnType("jsonb");
            }
        });

        modelBuilder.Entity<ChannelConnection>(b =>
        {
            b.ToTable("channel_connections");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Slug).IsUnique();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.ChannelType).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.AuthType).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.InboundSecretMask).HasMaxLength(64);
            b.Property(x => x.AuthMask).HasMaxLength(120);
            ConfigureJsonProperty(b.Property(x => x.ChatwootConfig), isPostgres);
            ConfigureJsonProperty(b.Property(x => x.GenericConfig), isPostgres);
            b.HasOne<WorkflowDefinition>()
                .WithMany()
                .HasForeignKey(x => x.WorkflowId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureJsonProperty<T>(
        Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<T> builder,
        bool isPostgres) where T : class, new()
    {
        var converter = new ValueConverter<T, string>(
            v => JsonSerializer.Serialize(v, JsonOpts),
            v => string.IsNullOrWhiteSpace(v) ? new T() : JsonSerializer.Deserialize<T>(v, JsonOpts) ?? new T());

        var comparer = new ValueComparer<T>(
            (a, b) => JsonSerializer.Serialize(a, JsonOpts) == JsonSerializer.Serialize(b, JsonOpts),
            v => JsonSerializer.Serialize(v, JsonOpts).GetHashCode(),
            v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, JsonOpts), JsonOpts) ?? new T());

        builder.HasConversion(converter);
        builder.Metadata.SetValueComparer(comparer);
        if (isPostgres)
        {
            builder.HasColumnType("jsonb");
        }
    }
}
