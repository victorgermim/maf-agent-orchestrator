using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MafOrchestrator.Server.Adapters.Outbound.Persistence;

public sealed class OrchestratorDbContextFactory : IDesignTimeDbContextFactory<OrchestratorDbContext>
{
    public OrchestratorDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<OrchestratorDbContext>();
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=maf_orchestrator;Username=orchestrator;Password=orchestrator_dev";
        optionsBuilder.UseNpgsql(cs);
        return new OrchestratorDbContext(optionsBuilder.Options);
    }
}
