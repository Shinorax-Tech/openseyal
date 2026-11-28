using System.Text.Json;
using OpenAI.Chat;
using Seyal.Domain.Enums;

namespace Seyal.Features.Agent.Tools;

public class DraftReimbursementClaimTool : IAgentTool
{
    public string Name => "draft_reimbursement_claim";
    public string Description => "Drafts a reimbursement claim form. Use this when the user needs to claim an expense.";
    public string[] RequiredPermissions => [];

    public ChatTool GetToolDefinition()
    {
        var reimbursementTypesJson = JsonSerializer.Serialize(Enum.GetNames<ReimbursementType>());
        var schema = $$"""
                       {
                           "type": "object",
                           "properties": {
                               "amount": { "type": "number", "description": "The amount being claimed." },
                               "reimbursementType": { "type": "string", "enum": {{reimbursementTypesJson}}, "description": "The category of the reimbursement." },
                               "description": { "type": "string", "description": "A short note explaining the expense." }
                           },
                           "required": ["amount", "reimbursementType", "description"],
                           "additionalProperties": false
                       }
                       """;

        return ChatTool.CreateFunctionTool(Name, Description, BinaryData.FromString(schema));
    }

    public Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                              Guid organizationId,
                                              Guid employeeId,
                                              CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(argumentsJson);
        var root = doc.RootElement;

        var amount = root.GetProperty("amount").GetDecimal();
        var typeStr = root.GetProperty("reimbursementType").GetString()!;
        var description = root.GetProperty("description").GetString()!;

        if (!Enum.TryParse<ReimbursementType>(typeStr, true, out var reimbursementType))
            return Task.FromResult(AgentToolResult.Text($"Error: Invalid reimbursement type '{typeStr}'."));

        // NOTE: UI MUST handle the file upload block
        return Task.FromResult(
            AgentToolResult.Widget(
                new
                {
                    amount,
                    reimbursementType = reimbursementType.ToString(),
                    description
                }));
    }
}