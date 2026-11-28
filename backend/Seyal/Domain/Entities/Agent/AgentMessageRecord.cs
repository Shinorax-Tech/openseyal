namespace Seyal.Domain.Entities.Agent;

public class AgentMessageRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    // e.g., "system", "user", "assistant", "tool"
    public string Role { get; set; } = string.Empty;

    public string? Content { get; set; }

    // If this message is a response TO a tool call
    public string? ToolCallId { get; set; }

    // If this message is the assistant requesting a tool call
    public List<AgentToolCallRecord> ToolCalls { get; set; } = [];

    public DateTime CreatedAt { get; set; }
}

public class AgentToolCallRecord
{
    public string Id { get; set; } = string.Empty;
    public string FunctionName { get; set; } = string.Empty;
    public string FunctionArguments { get; set; } = string.Empty;
}