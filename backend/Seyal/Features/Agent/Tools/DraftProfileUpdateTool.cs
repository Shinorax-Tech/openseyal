using System.Text.Json;
using OpenAI.Chat;

namespace Seyal.Features.Agent.Tools;

public class DraftProfileUpdateTool : IAgentTool
{
    public string Name => "draft_profile_update";
    public string Description => "Drafts an update to the user's personal contact information.";
    public string[] RequiredPermissions => [];

    public ChatTool GetToolDefinition()
        => ChatTool.CreateFunctionTool(
            Name,
            Description,
            BinaryData.FromBytes(
                """
                    {
                        "type": "object",
                        "properties": {
                            "phone": { "type": ["string", "null"], "description": "Primary phone number" },
                            "alternatePhone": { "type": ["string", "null"], "description": "Alternate phone number" }
                        },
                        "additionalProperties": false
                    }
                    """u8.ToArray()));

    public Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                              Guid organizationId,
                                              Guid employeeId,
                                              CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(argumentsJson);
        var root = doc.RootElement;

        var phone = root.TryGetProperty("phone", out var phoneEl) && phoneEl.ValueKind == JsonValueKind.String
                        ? phoneEl.GetString()
                        : null;

        var alternatePhone = root.TryGetProperty("alternatePhone", out var altPhoneEl) &&
                             altPhoneEl.ValueKind == JsonValueKind.String
                                 ? altPhoneEl.GetString()
                                 : null;

        return Task.FromResult(AgentToolResult.Widget(new { phone, alternatePhone }));
    }
}