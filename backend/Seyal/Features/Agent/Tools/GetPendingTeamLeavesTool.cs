using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;

namespace Seyal.Features.Agent.Tools;

public class GetPendingTeamLeavesTool(AppDbContext dbContext) : IAgentTool
{
    public string Name => "get_pending_team_leaves";

    public string Description
        => "Fetches pending leave requests for employees who directly report to the current user.";

    public string[] RequiredPermissions => [AppPermissions.LeavesApprove];

    public ChatTool GetToolDefinition()
        => ChatTool.CreateFunctionTool(
            Name,
            Description,
            BinaryData.FromBytes(
                """
                    {
                        "type": "object",
                        "properties": {
                            "limit": { "type": "integer", "description": "Maximum number of requests to fetch (default 5)." }
                        },
                        "additionalProperties": false
                    }
                    """u8.ToArray()));

    public async Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                                    Guid organizationId,
                                                    Guid employeeId,
                                                    CancellationToken ct)
    {
        var limit = 5;

        if (!string.IsNullOrWhiteSpace(argumentsJson))
        {
            using var doc = JsonDocument.Parse(argumentsJson);
            if (doc.RootElement.TryGetProperty("limit", out var limitEl) && limitEl.ValueKind == JsonValueKind.Number)
                limit = limitEl.GetInt32();
        }

        var requests = await dbContext.LeaveRequests
                                      .Include(l => l.Employee).ThenInclude(e => e.User)
                                      .AsNoTracking()
                                      .Where(l => l.Employee.Supervisors.Any(s => s.SupervisorId == employeeId) &&
                                                  l.Status == RequestStatus.Pending)
                                      .OrderBy(l => l.StartDate)
                                      .Take(limit)
                                      .Select(l => new
                                      {
                                          leaveRequestId = l.Id,
                                          employeeCode = l.Employee.EmployeeCode,
                                          employeeName = $"{l.Employee.User.FirstName} {l.Employee.User.LastName}",
                                          startDate = l.StartDate,
                                          endDate = l.EndDate,
                                          type = l.Type.ToString(),
                                          reason = l.Reason,
                                          totalDays = l.TotalDays
                                      })
                                      .ToListAsync(ct);

        if (requests.Count == 0)
            return AgentToolResult.Text("There are no pending leave requests from your team.");

        return AgentToolResult.Widget(
            new { requests },
            "Here are the pending leave requests from your team. You can review them below.");
    }
}