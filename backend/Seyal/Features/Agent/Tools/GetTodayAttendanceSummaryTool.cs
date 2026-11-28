using OpenAI.Chat;
using Seyal.Data;
using Seyal.Features.Common.Services;

namespace Seyal.Features.Agent.Tools;

public class GetTodayAttendanceSummaryTool(AppDbContext dbContext,
                                           ITimezoneService timezoneService,
                                           TimeProvider timeProvider) : IAgentTool
{
    public string Name => "get_today_attendance_summary";
    public string Description => "Retrieves the user's active or completed attendance session for today.";
    public string[] RequiredPermissions => [];

    public ChatTool GetToolDefinition()
        => ChatTool.CreateFunctionTool(
            Name,
            Description,
            BinaryData.FromBytes(
                """
                    {
                        "type": "object",
                        "properties": {},
                        "additionalProperties": false
                    }
                    """u8.ToArray()));

    public async Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                                    Guid organizationId,
                                                    Guid employeeId,
                                                    CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .AsNoTracking()
                                      .Where(e => e.Id == employeeId)
                                      .Select(e => new { e.BranchId })
                                      .FirstOrDefaultAsync(ct);

        if (employee == null)
            return AgentToolResult.Text("Error: Employee not found.");

        var tzInfo = await timezoneService.GetEffectiveTimezoneAsync(organizationId, employee.BranchId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, tzInfo);
        var today = DateOnly.FromDateTime(localNow);

        var session = await dbContext.AttendanceSessions
                                     .AsNoTracking()
                                     .Where(a => a.EmployeeId == employeeId && a.Date == today)
                                     .Select(a => new
                                     {
                                         checkIn = a.CheckIn,
                                         checkOut = a.CheckOut,
                                         totalMinutes = a.TotalMinutes,
                                         date = a.Date
                                     })
                                     .FirstOrDefaultAsync(ct);

        if (session == null)
        {
            return AgentToolResult.Widget(
                new { status = "NotClockedIn", date = today },
                "You haven't clocked in today.");
        }

        var status = session.checkOut.HasValue ? "Completed" : "Active";

        return AgentToolResult.Widget(
            new { status, session.checkIn, session.checkOut, session.totalMinutes, date = today },
            $"Your attendance session is {status}.");
    }
}