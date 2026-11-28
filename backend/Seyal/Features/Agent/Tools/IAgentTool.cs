using OpenAI.Chat;

namespace Seyal.Features.Agent.Tools;

public class AgentToolResult
{
    public string LlmMessage { get; private set; } = string.Empty;
    public object? WidgetData { get; private set; }

    public bool IsWidget => WidgetData != null;

    public static AgentToolResult Text(string message)
        => new() { LlmMessage = message };

    public static AgentToolResult Widget(object data,
                                         string llmMessage =
                                             "I have successfully presented the form to the user. Ask them to review and submit it.")
        => new() { LlmMessage = llmMessage, WidgetData = data };
}

public interface IAgentTool
{
    string Name { get; }
    string Description { get; }
    string[] RequiredPermissions { get; }
    ChatTool GetToolDefinition();

    Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                       Guid organizationId,
                                       Guid employeeId,
                                       CancellationToken ct);
}