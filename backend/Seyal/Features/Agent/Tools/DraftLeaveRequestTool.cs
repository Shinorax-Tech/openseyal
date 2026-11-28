using System.Globalization;
using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;

namespace Seyal.Features.Agent.Tools;

public class DraftLeaveRequestTool(AppDbContext dbContext, ILeaveCalculationEngine leaveEngine) : IAgentTool
{
    public string Name => "draft_leave_request";

    public string Description
        => "Drafts a leave request form for the user to review and submit. Use this when the user says they want to take time off.";

    public string[] RequiredPermissions => [];

    public ChatTool GetToolDefinition()
    {
        var leaveTypesJson = JsonSerializer.Serialize(Enum.GetNames<LeaveType>());
        var schema = $$"""
                       {
                           "type": "object",
                           "properties": {
                               "startDate": { "type": "string", "description": "Start date in YYYY-MM-DD format" },
                               "endDate": { "type": "string", "description": "End date in YYYY-MM-DD format" },
                               "leaveType": { "type": "string", "enum": {{leaveTypesJson}} },
                               "isHalfDay": { "type": "boolean" },
                               "reason": { "type": "string" }
                           },
                           "required": ["startDate", "endDate", "leaveType", "isHalfDay", "reason"],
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
        var root = doc.RootElement;

        var startDateStr = root.GetProperty("startDate").GetString()!;
        var endDateStr = root.GetProperty("endDate").GetString()!;
        var leaveTypeStr = root.GetProperty("leaveType").GetString()!;
        var isHalfDay = root.GetProperty("isHalfDay").GetBoolean();
        var reason = root.GetProperty("reason").GetString()!;

        if (!DateOnly.TryParse(startDateStr, CultureInfo.InvariantCulture, out var startDate) ||
            !DateOnly.TryParse(endDateStr, CultureInfo.InvariantCulture, out var endDate))
            return AgentToolResult.Text("Error: Invalid date format. Must be YYYY-MM-DD.");

        if (!Enum.TryParse<LeaveType>(leaveTypeStr, true, out var leaveType))
            return AgentToolResult.Text($"Error: Invalid leave type '{leaveTypeStr}'.");

        var employee = await dbContext.Employees
                                      .Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        var holidays = await dbContext.PublicHolidays
                                      .AsNoTracking()
                                      .Where(h => h.Date >= startDate &&
                                                  h.Date <= endDate &&
                                                  (h.BranchId == null || h.BranchId == employee!.BranchId))
                                      .ToListAsync(ct);

        var effectiveProfile = employee?.WorkWeekProfile ?? employee?.Branch?.WorkWeekProfile ?? new WorkWeekProfile();

        try
        {
            var result =
                leaveEngine.CalculateLeaveCost(startDate, endDate, leaveType, isHalfDay, effectiveProfile, holidays);

            if (result.TotalDeductibleDays == 0)
            {
                return AgentToolResult.Text(
                    "Error: The selected date range contains no chargeable working days. Tell the user they don't need to apply for leave.");
            }

            return AgentToolResult.Widget(
                new
                {
                    startDate,
                    endDate,
                    leaveType,
                    isHalfDay,
                    reason,
                    systemCalculatedDays = result.TotalDeductibleDays
                });
        }
        catch (Exception ex)
        {
            return AgentToolResult.Text($"Error validating leave request: {ex.Message}");
        }
    }
}