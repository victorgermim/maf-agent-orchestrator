using System.Text.RegularExpressions;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;

namespace MafOrchestrator.Core.Domain.Validation;

public static partial class WorkflowValidator
{
    [GeneratedRegex(@"^[a-z0-9][a-z0-9_-]{0,48}$")]
    private static partial Regex KeyRegex();

    public static void Validate(WorkflowDefinition workflow)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(workflow.Name))
        {
            errors.Add("Workflow name is required.");
        }

        if (string.IsNullOrWhiteSpace(workflow.Slug) || !KeyRegex().IsMatch(workflow.Slug))
        {
            errors.Add("Workflow slug must be lowercase alphanumeric with '-' or '_' (max 49 chars).");
        }

        if (workflow.MaxHandoffs is < 1 or > 20)
        {
            errors.Add("MaxHandoffs must be between 1 and 20.");
        }

        if (workflow.Agents.Count == 0)
        {
            errors.Add("Workflow must contain at least one agent.");
        }

        var agentKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var agent in workflow.Agents)
        {
            if (string.IsNullOrWhiteSpace(agent.Key) || !KeyRegex().IsMatch(agent.Key))
            {
                errors.Add($"Agent key '{agent.Key}' must be lowercase alphanumeric with '-' or '_' (max 49 chars).");
                continue;
            }

            if (!agentKeys.Add(agent.Key))
            {
                errors.Add($"Duplicate agent key '{agent.Key}'.");
            }

            if (string.IsNullOrWhiteSpace(agent.Name))
            {
                errors.Add($"Agent '{agent.Key}' must have a display name.");
            }

            if (agent.Temperature is < 0f or > 2f)
            {
                errors.Add($"Agent '{agent.Key}' temperature must be between 0.0 and 2.0.");
            }

            if (agent.TopP is < 0f or > 1f)
            {
                errors.Add($"Agent '{agent.Key}' TopP must be between 0.0 and 1.0.");
            }

            if (agent.MaxTokens is <= 0)
            {
                errors.Add($"Agent '{agent.Key}' MaxTokens must be greater than 0.");
            }
        }

        if (workflow.Agents.Count > 0)
        {
            if (string.IsNullOrWhiteSpace(workflow.EntryAgentKey))
            {
                workflow.EntryAgentKey = workflow.Agents.OrderBy(a => a.Order).First().Key;
            }
            else if (!agentKeys.Contains(workflow.EntryAgentKey))
            {
                errors.Add($"EntryAgentKey '{workflow.EntryAgentKey}' does not match any agent in this workflow.");
            }
        }

        if (workflow.Mode == OrchestrationMode.Handoff)
        {
            var seenEdges = new HashSet<(string From, string To)>();
            foreach (var route in workflow.HandoffRoutes)
            {
                if (!agentKeys.Contains(route.FromAgentKey))
                {
                    errors.Add($"Handoff route source '{route.FromAgentKey}' does not exist.");
                }

                if (!agentKeys.Contains(route.ToAgentKey))
                {
                    errors.Add($"Handoff route target '{route.ToAgentKey}' does not exist.");
                }

                if (string.Equals(route.FromAgentKey, route.ToAgentKey, StringComparison.Ordinal))
                {
                    errors.Add($"Agent '{route.FromAgentKey}' cannot hand off to itself.");
                }

                if (!seenEdges.Add((route.FromAgentKey, route.ToAgentKey)))
                {
                    errors.Add($"Duplicate handoff route from '{route.FromAgentKey}' to '{route.ToAgentKey}'.");
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }
}
