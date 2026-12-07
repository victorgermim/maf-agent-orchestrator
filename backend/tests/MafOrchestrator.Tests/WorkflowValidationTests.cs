using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;
using MafOrchestrator.Core.Domain.Validation;
using Xunit;

namespace MafOrchestrator.Tests;

public sealed class WorkflowValidationTests
{
    [Fact]
    public void Valid_Handoff_Workflow_Passes_Validation()
    {
        var wf = new WorkflowDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Support",
            Slug = "support-team",
            Mode = OrchestrationMode.Handoff,
            EntryAgentKey = "router",
            MaxHandoffs = 5,
            Agents =
            [
                new AgentDefinition { Key = "router", Name = "Router", SystemPrompt = "Route" },
                new AgentDefinition { Key = "billing", Name = "Billing", SystemPrompt = "Bill" }
            ],
            HandoffRoutes =
            [
                new HandoffRouteDefinition { FromAgentKey = "router", ToAgentKey = "billing", Reason = "Billing inquiry" }
            ]
        };

        WorkflowValidator.Validate(wf);
    }

    [Fact]
    public void Duplicate_Agent_Keys_Throws_DomainValidationException()
    {
        var wf = new WorkflowDefinition
        {
            Name = "Dup",
            Slug = "dup-test",
            Mode = OrchestrationMode.Single,
            EntryAgentKey = "agent-a",
            Agents =
            [
                new AgentDefinition { Key = "agent-a", Name = "A1" },
                new AgentDefinition { Key = "agent-a", Name = "A2" }
            ]
        };

        Assert.Throws<DomainValidationException>(() => WorkflowValidator.Validate(wf));
    }

    [Fact]
    public void Self_Handoff_Route_Throws_DomainValidationException()
    {
        var wf = new WorkflowDefinition
        {
            Name = "Self",
            Slug = "self-handoff",
            Mode = OrchestrationMode.Handoff,
            EntryAgentKey = "agent-a",
            Agents = [new AgentDefinition { Key = "agent-a", Name = "A" }],
            HandoffRoutes = [new HandoffRouteDefinition { FromAgentKey = "agent-a", ToAgentKey = "agent-a" }]
        };

        Assert.Throws<DomainValidationException>(() => WorkflowValidator.Validate(wf));
    }

    [Fact]
    public void Http_Tool_With_Placeholders_In_Url_Validates_Cleanly()
    {
        var tool = new HttpToolDefinition
        {
            Name = "get_user_by_id",
            DisplayName = "Get User",
            Description = "Fetch user profile",
            Method = HttpToolMethod.GET,
            UrlTemplate = "https://api.example.com/users/{{userId}}/orders/{{orderId}}",
            Parameters =
            [
                new ToolParameterDefinition { Name = "userId", Type = ParameterValueType.String, Required = true },
                new ToolParameterDefinition { Name = "orderId", Type = ParameterValueType.Integer, Required = true }
            ]
        };

        ToolValidator.ValidateHttpTool(tool);
    }

    [Fact]
    public void Invalid_Http_Tool_Name_Throws_DomainValidationException()
    {
        var tool = new HttpToolDefinition
        {
            Name = "123 invalid name",
            Description = "desc",
            UrlTemplate = "https://api.example.com/test"
        };

        Assert.Throws<DomainValidationException>(() => ToolValidator.ValidateHttpTool(tool));
    }
}
