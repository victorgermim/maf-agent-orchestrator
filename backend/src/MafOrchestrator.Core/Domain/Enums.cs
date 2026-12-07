namespace MafOrchestrator.Core.Domain;

/// <summary>
/// Orchestration topology supported by Microsoft Agent Framework.
/// </summary>
public enum OrchestrationMode
{
    Single = 0,
    Handoff = 1,
    Sequential = 2,
    Concurrent = 3
}

public enum LlmProviderType
{
    OpenAI = 0,
    AzureOpenAI = 1,
    OpenAICompatible = 2
}

public enum ToolAuthType
{
    None = 0,
    Bearer = 1,
    ApiKeyHeader = 2,
    ApiKeyQuery = 3,
    Basic = 4,
    CustomHeaders = 5
}

public enum HttpToolMethod
{
    GET = 0,
    POST = 1,
    PUT = 2,
    PATCH = 3,
    DELETE = 4
}

public enum ParameterValueType
{
    String = 0,
    Number = 1,
    Integer = 2,
    Boolean = 3,
    Array = 4,
    Object = 5
}

public enum MessageRole
{
    User = 0,
    Assistant = 1,
    System = 2
}

public enum ChannelType
{
    Chatwoot = 0,
    GenericWebhook = 1
}
