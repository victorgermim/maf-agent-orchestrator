using System.Text.RegularExpressions;
using MafOrchestrator.Core.Domain.Exceptions;
using MafOrchestrator.Core.Domain.Models;

namespace MafOrchestrator.Core.Domain.Validation;

public static partial class ToolValidator
{
    [GeneratedRegex(@"^[a-zA-Z_][a-zA-Z0-9_-]{0,63}$")]
    private static partial Regex FunctionNameRegex();

    [GeneratedRegex(@"^[a-z0-9][a-z0-9_-]{0,48}$")]
    private static partial Regex SlugRegex();

    [GeneratedRegex(@"\{\{([a-zA-Z0-9_.-]+)\}\}")]
    private static partial Regex PlaceholderRegex();

    public static void ValidateHttpTool(HttpToolDefinition tool)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(tool.Name) || !FunctionNameRegex().IsMatch(tool.Name))
        {
            errors.Add("Tool name must start with a letter or underscore and contain only letters, digits, '_' or '-' (max 64 chars).");
        }

        if (string.IsNullOrWhiteSpace(tool.Description))
        {
            errors.Add("Tool description is required so the LLM knows when to call it.");
        }

        if (!TryValidateHttpUrlTemplate(tool.UrlTemplate, out var urlError))
        {
            errors.Add(urlError!);
        }

        if (tool.TimeoutSeconds is < 1 or > 120)
        {
            errors.Add("TimeoutSeconds must be between 1 and 120.");
        }

        if (tool.MaxResponseBytes is < 1024 or > 1_048_576)
        {
            errors.Add("MaxResponseBytes must be between 1024 and 1048576.");
        }

        var seenParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var param in tool.Parameters)
        {
            if (string.IsNullOrWhiteSpace(param.Name) || !FunctionNameRegex().IsMatch(param.Name))
            {
                errors.Add($"Invalid parameter name '{param.Name}'.");
                continue;
            }

            if (!seenParams.Add(param.Name))
            {
                errors.Add($"Duplicate parameter name '{param.Name}'.");
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }

    public static void ValidateMcpServer(McpServerDefinition server)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(server.Name))
        {
            errors.Add("MCP server name is required.");
        }

        if (string.IsNullOrWhiteSpace(server.Slug) || !SlugRegex().IsMatch(server.Slug))
        {
            errors.Add("MCP server slug must be lowercase alphanumeric with '-' or '_' (max 49 chars).");
        }

        if (!TryValidateAbsoluteHttpUrl(server.EndpointUrl, out var urlError))
        {
            errors.Add(urlError!);
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }

    public static void ValidateProvider(LlmProviderProfile provider)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(provider.Name))
        {
            errors.Add("Provider name is required.");
        }

        if (string.IsNullOrWhiteSpace(provider.DefaultModel))
        {
            errors.Add("Default model is required.");
        }

        if (provider.ProviderType is LlmProviderType.AzureOpenAI or LlmProviderType.OpenAICompatible)
        {
            if (string.IsNullOrWhiteSpace(provider.BaseUrl))
            {
                errors.Add($"BaseUrl is required for {provider.ProviderType} providers.");
            }
            else if (!TryValidateAbsoluteHttpUrl(provider.BaseUrl, out var baseUrlError))
            {
                errors.Add(baseUrlError!);
            }
        }
        else if (!string.IsNullOrWhiteSpace(provider.BaseUrl) && !TryValidateAbsoluteHttpUrl(provider.BaseUrl, out var optBaseError))
        {
            errors.Add(optBaseError!);
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }

    public static void ValidateChannel(ChannelConnection channel)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(channel.Name))
        {
            errors.Add("Channel name is required.");
        }

        if (string.IsNullOrWhiteSpace(channel.Slug) || !SlugRegex().IsMatch(channel.Slug))
        {
            errors.Add("Channel slug must be lowercase alphanumeric with '-' or '_' (max 49 chars).");
        }

        if (channel.WorkflowId == Guid.Empty)
        {
            errors.Add("A target WorkflowId is required.");
        }

        if (channel.ChannelType == ChannelType.Chatwoot)
        {
            if (!TryValidateAbsoluteHttpUrl(channel.ChatwootConfig.BaseUrl, out var urlError))
            {
                errors.Add($"Chatwoot BaseUrl: {urlError}");
            }

            if (channel.ChatwootConfig.AccountId is <= 0)
            {
                errors.Add("Chatwoot AccountId must be greater than 0 when specified.");
            }
        }
        else if (channel.ChannelType == ChannelType.GenericWebhook)
        {
            if (string.IsNullOrWhiteSpace(channel.GenericConfig.MessagePath))
            {
                errors.Add("Generic webhook MessagePath is required.");
            }

            if (!string.IsNullOrWhiteSpace(channel.GenericConfig.ReplyUrlTemplate) &&
                !TryValidateHttpUrlTemplate(channel.GenericConfig.ReplyUrlTemplate, out var replyUrlError))
            {
                errors.Add($"ReplyUrlTemplate: {replyUrlError}");
            }
        }

        if (errors.Count > 0)
        {
            throw new DomainValidationException(errors);
        }
    }

    public static bool TryValidateHttpUrlTemplate(string? urlTemplate, out string? error)
    {
        if (string.IsNullOrWhiteSpace(urlTemplate))
        {
            error = "UrlTemplate is required.";
            return false;
        }

        var normalized = PlaceholderRegex().Replace(urlTemplate.Trim(), "sample");
        return TryValidateAbsoluteHttpUrl(normalized, out error);
    }

    public static bool TryValidateAbsoluteHttpUrl(string? url, out string? error)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            error = "Endpoint URL is required.";
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "URL must be a valid absolute http:// or https:// address.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "URL must not contain embedded userinfo credentials.";
            return false;
        }

        error = null;
        return true;
    }
}
