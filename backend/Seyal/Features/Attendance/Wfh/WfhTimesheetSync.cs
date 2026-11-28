using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common.Services;

namespace Seyal.Features.Attendance.Wfh;

internal static class WfhTimesheetSync
{
    // WFH actions affect existing active sheets only. Pending is a workflow rule, not daily evaluation.
    internal static async Task RecalculateAsync(AppDbContext db,
                                                IAttendanceTimesheetSyncService sync,
                                                ITimezoneService timezone,
                                                TimeProvider clock,
                                                WfhRequest request,
                                                CancellationToken ct)
    {
        var sheets = await db.TimeSheets.Where(t => t.OrganizationId == request.OrganizationId &&
                                                    t.EmployeeId == request.EmployeeId &&
                                                    t.Date >= request.StartDate &&
                                                    t.Date <= request.EndDate)
                             .OrderBy(t => t.Date).ToListAsync(ct);

        foreach (var existing in sheets)
        {
            var sheet = await sync.RecalculateDailyTimesheetAsync(
                            request.OrganizationId,
                            request.EmployeeId,
                            existing.Date,
                            ct);
            var assignment = await new EmployeeAssignmentService(db, clock)
                                 .ResolveAsync(request.OrganizationId, request.EmployeeId, sheet.Date, ct) ??
                             throw new ApiException(409, "The dated employee assignment is unavailable.");
            var tz = await timezone.GetEffectiveTimezoneAsync(request.OrganizationId, assignment.BranchId, ct);
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, tz));

            // Sessions are not changed by WFH workflows; approval changes are reconciled by the sync service.
            if (sheet.Date >= today &&
                !await db.AttendanceSessions.AnyAsync(
                     s => s.OrganizationId == request.OrganizationId &&
                          s.EmployeeId == request.EmployeeId &&
                          s.Date == sheet.Date,
                     ct))
            {
                sheet.Status = AttendanceStatus.Pending;
                sheet.HoursWorked = 0;
            }
        }
    }
}