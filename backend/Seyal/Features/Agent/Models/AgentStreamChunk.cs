using System.Text.Json.Serialization;

namespace Seyal.Features.Agent.Models;

public class AgentStreamChunk
{
    public string? Content { get; set; }
    public bool IsError { get; set; }

    // UI Trigger Fields
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WidgetName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? WidgetData { get; set; }
}