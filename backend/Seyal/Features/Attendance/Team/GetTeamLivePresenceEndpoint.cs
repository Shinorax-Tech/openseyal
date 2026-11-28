using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Team;

public class GetTeamLivePresenceEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser,
                                         IStorageService storageService)
    : Endpoint<GetTeamLivePresenceRequest, Paging<TeamLivePresenceResponse>>
{
    public override void Configure()
    {
        Get("attendance/team/live");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetTeamLivePresenceRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null || currentUser.OrganizationId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var targetDate = req.Date ?? currentUser.ScopeDate;
        var today = currentUser.ScopeDate;
        var cdnPrefix = storageService.PublicCdnPrefix;

        var query = TeamPresenceQueries.VisibleAssignments(dbContext, currentUser, targetDate).AsNoTracking();

        var projected = query.Select(e => new TeamLivePresenceResponse
        {
            EmployeeId = e.Employee.Id,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User.FirstName + " " + e.Employee.User.LastName,
            ProfileImageUrl = e.Employee.ProfileImage != null ? cdnPrefix + e.Employee.ProfileImage.ObjectKey : null,
            BranchId = e.BranchId,
            BranchName = e.Branch.Name,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.Department != null ? e.Department.Name : null,
            ShiftName = e.Shift != null ? e.Shift.Name : null,
            ShiftStartTime = e.Shift != null ? e.Shift.StartTime : null,
            ShiftEndTime = e.Shift != null ? e.Shift.EndTime : null,
            IsClockedIn =
                e.Employee.AttendanceSessions.Any(s
                    => s.Date == targetDate && s.CheckOut == null && s.DeletedAt == null),
            ActiveSessionId = e.Employee.AttendanceSessions
                               .Where(s => s.Date == targetDate && s.CheckOut == null && s.DeletedAt == null)
                               .Select(s => (Guid?)s.Id)
                               .FirstOrDefault(),
            FirstCheckInToday = e.Employee.AttendanceSessions
                                 .Where(s => s.Date == targetDate && s.DeletedAt == null)
                                 .Min(s => (DateTime?)s.CheckIn),
            LastCheckOutToday = e.Employee.AttendanceSessions
                                 .Where(s => s.Date == targetDate && s.CheckOut != null && s.DeletedAt == null)
                                 .Max(s => s.CheckOut),
            TotalMinutesWorkedToday = e.Employee.AttendanceSessions
                                       .Where(s => s.Date == targetDate && s.DeletedAt == null)
                                       .Sum(s => s.TotalMinutes ?? 0),
            TotalHoursWorkedToday = e.Employee.TimeSheets
                                     .Where(t => t.Date == targetDate && t.DeletedAt == null)
                                     .Select(t => t.HoursWorked)
                                     .FirstOrDefault(),
            HoursObservedToday = e.Employee.TimeSheets
                                  .Where(t => t.Date == targetDate && t.DeletedAt == null)
                                  .Select(t => t.HoursObserved)
                                  .FirstOrDefault(),
            Status = dbContext.WfhRequests.Any(r =>
                         r.EmployeeId == e.Employee.Id &&
                         r.StartDate <= targetDate &&
                         r.EndDate >= targetDate &&
                         r.Status == RequestStatus.Approved)
                         ? e.Employee.AttendanceSessions.Any(s => s.Date == targetDate && s.DeletedAt == null)
                               ? AttendanceStatus.WorkFromHome
                               : targetDate >= today
                                   ? AttendanceStatus.Pending
                                   : e.Employee.TimeSheets
                                      .Where(t => t.Date == targetDate && t.DeletedAt == null)
                                      .Select(t => (AttendanceStatus?)t.Status)
                                      .FirstOrDefault() ??
                                     AttendanceStatus.Absent
                         : e.Employee.TimeSheets
                            .Where(t => t.Date == targetDate && t.DeletedAt == null)
                            .Select(t => (AttendanceStatus?)t.Status)
                            .FirstOrDefault() ??
                           AttendanceStatus.Pending,
            TrackingMode = e.Branch.AttendancePolicy != null &&
                           e.Branch.AttendancePolicy.DeletedAt == null
                               ? e.Branch.AttendancePolicy.TrackingMode
                               : LocationTrackingMode.None,
            HasGpsRoute = e.Employee.AttendanceSessions
                           .Any(s => s.Date == targetDate &&
                                     s.DeletedAt == null &&
                                     (s.CheckInLocation != null || s.RoutePings.Count > 0))
        });

        var result = await projected.GridifyAsync(req, ct);
        await Send.OkAsync(result, ct);
    }
}