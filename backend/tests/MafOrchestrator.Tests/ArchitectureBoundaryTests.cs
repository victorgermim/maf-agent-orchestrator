using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Ports.Inbound;
using MafOrchestrator.Core.Ports.Outbound;
using Xunit;

namespace MafOrchestrator.Tests;

public sealed class ArchitectureBoundaryTests
{
    [Fact]
    public void Core_Hexagon_Has_Zero_External_Framework_Or_Adapter_Dependencies()
    {
        var coreAsm = typeof(WorkflowDefinition).Assembly;
        var referenced = coreAsm.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain(referenced, n => n.StartsWith("MafOrchestrator.Server", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("Microsoft.Agents.AI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("Microsoft.Extensions.AI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("OpenAI", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("ModelContextProtocol", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, n => n.StartsWith("Scalar", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Core_Exposes_Explicit_Inbound_And_Outbound_Port_Interfaces()
    {
        var coreAsm = typeof(WorkflowDefinition).Assembly;
        var inboundPorts = coreAsm.GetTypes()
            .Where(t => t.IsInterface && t.Namespace == typeof(IWorkflowUseCase).Namespace)
            .Select(t => t.Name)
            .ToList();
        var outboundPorts = coreAsm.GetTypes()
            .Where(t => t.IsInterface && t.Namespace == typeof(IOrchestratorStore).Namespace)
            .Select(t => t.Name)
            .ToList();

        Assert.Contains(nameof(IProviderUseCase), inboundPorts);
        Assert.Contains(nameof(IHttpToolUseCase), inboundPorts);
        Assert.Contains(nameof(IMcpServerUseCase), inboundPorts);
        Assert.Contains(nameof(IWorkflowUseCase), inboundPorts);
        Assert.Contains(nameof(IChatOrchestrationUseCase), inboundPorts);
        Assert.Contains(nameof(IChannelUseCase), inboundPorts);

        Assert.Contains(nameof(IOrchestratorStore), outboundPorts);
        Assert.Contains(nameof(ISecretProtector), outboundPorts);
        Assert.Contains(nameof(IHttpToolRunner), outboundPorts);
        Assert.Contains(nameof(IMcpClientService), outboundPorts);
        Assert.Contains(nameof(IAgentWorkflowExecutor), outboundPorts);
        Assert.Contains(nameof(ISessionLockManager), outboundPorts);
        Assert.Contains(nameof(IChannelReplySender), outboundPorts);
        Assert.Contains(nameof(IBackgroundChannelDispatcher), outboundPorts);
    }
}
