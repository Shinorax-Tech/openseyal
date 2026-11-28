using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Enums;

namespace Seyal.Features.Agent.Tools;

public class GetLeaveBalanceTool(AppDbContext dbContext) : IAgentTool
{
    public string Name => "get_leave_balance";
    public string Description => "Fetches the current employee's available leave balance for a specific type of leave.";
    public string[] RequiredPermissions => [];

    public ChatTool GetToolDefinition()
    {
        var leaveTypesJson = JsonSerializer.Serialize(Enum.GetNames<LeaveType>());
        var schema = $$"""
                       {
                           "type": "object",
                           "properties": {
                               "leaveType": {
                                   "type": "string",
                                   "enum": {{leaveTypesJson}},
                                   "description": "The type of leave to check."
                               }
                           },
                           "required": ["leaveType"],
                           "additionalProperties": false
                       }
                       """;

        return ChatTool.CreateFunctionTool(Name, Description, BinaryData.FromString(schema));
    }

    public async Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                                    Guid organizationId,
                                                    Guid employeeId,
                                                    CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(argumentsJson);

        if (!doc.RootElement.TryGetProperty("leaveType", out var typeEl))
            return AgentToolResult.Text("Error: missing leaveType argument.");

        var typeStr = typeEl.GetString();

        if (!Enum.TryParse<LeaveType>(typeStr, true, out var leaveType))
            return AgentToolResult.Text($"Error: invalid leaveType '{typeStr}'.");

        var balanceRecord = await dbContext.LeaveBalances
                                           .AsNoTracking()
                                           .FirstOrDefaultAsync(
                                               b => b.EmployeeId == employeeId && b.LeaveType == leaveType,
                                               ct);

        var balance = balanceRecord?.Balance ?? 0m;

        return AgentToolResult.Text($"The current balance for {leaveType} leave is {balance} days.");
    }
}