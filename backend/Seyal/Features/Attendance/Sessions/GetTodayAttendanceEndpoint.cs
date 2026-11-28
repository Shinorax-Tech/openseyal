using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class TodaySessionDto
{
    public Guid Id { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public int? TotalMinutes { get; set; }
}

public class TodayAttendanceResponse
{
    public bool IsClockedIn { get; set; }
    public DateTime? ActiveSessionStart { get; set; }
    public int? ActiveSessionElapsedSeconds { get; set; }
    public decimal TotalHoursWorked { get; set; }
    public AttendanceStatus Status { get; set; }
    public bool IsApprovedWfh { get; set; }

    public LocationTrackingMode TrackingMode { get; set; }
    public int? PingIntervalMinutes { get; set; }

    public List<TodaySessionDto> Sessions { get; set; } = [];
}

public class GetTodayAttendanceEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        TimeProvider timeProvider,
                                        ITimezoneService tzService) : EndpointWithoutRequest<TodayAttendanceResponse>
{
    public override void Configure()
    {
        Get("attendance/sessions/me/today");
        Group<AttendanceGroup>();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (currentUser.EmployeeId == null || currentUser.OrganizationId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var branchId = await dbContext.Employees
                                      .Where(e => e.Id == currentUser.EmployeeId)
                                      .Select(e => e.BranchId)
                                      .FirstOrDefaultAsync(ct);

        var tzInfo = await tzService.GetEffectiveTimezoneAsync(currentUser.OrganizationId.Value, branchId, ct);
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tzInfo);
        var today = DateOnly.FromDateTime(localNow);

        // Find active open session across all dates (supports overnight shifts)
        var activeSession = await dbContext.AttendanceSessions.AuthorizeScope(
                                               currentUser,
                                               "",
                                               true)
                                           .AsNoTracking()
                                           .FirstOrDefaultAsync(
                                               s => s.EmployeeId == currentUser.EmployeeId && s.CheckOut == null,
                                               ct);

        int? elapsedSeconds = null;
        if (activeSession != null)
            elapsedSeconds = (int)(nowUtc - activeSession.CheckIn).TotalSeconds;

        var sessions = await dbContext.AttendanceSessions.AuthorizeScope(
                                          currentUser,
                                          "",
                                          true)
                                      .AsNoTracking()
                                      .Where(s => s.EmployeeId == currentUser.EmployeeId &&
                                                  (s.Date == today ||
                                                   (activeSession != null && s.Id == activeSession.Id)))
                                      .OrderBy(s => s.CheckIn)
                                      .ToListAsync(ct);

        var timeSheet = await dbContext.TimeSheets
                                       .AsNoTracking()
                                       .FirstOrDefaultAsync(
                                           t => t.EmployeeId == currentUser.EmployeeId && t.Date == today,
                                           ct);
        var isApprovedWfh = await dbContext.WfhRequests.AsNoTracking().AnyAsync(
                                r => r.EmployeeId == currentUser.EmployeeId &&
                                     r.Status == RequestStatus.Approved &&
                                     r.StartDate <= today &&
                                     r.EndDate >= today,
                                ct);

        var policy = await dbContext.AttendancePolicies
                                    .AsNoTracking()
                                    .Where(p => p.OrganizationId == currentUser.OrganizationId.Value &&
                                                (p.BranchId == branchId || p.BranchId == null))
                                    .OrderByDescending(p => p.BranchId != null)
                                    .FirstOrDefaultAsync(ct);

        var response = new TodayAttendanceResponse
        {
            IsClockedIn = activeSession != null,
            ActiveSessionStart = activeSession?.CheckIn,
            ActiveSessionElapsedSeconds = elapsedSeconds,
            TotalHoursWorked = Math.Round(
                (timeSheet?.HoursWorked ?? 0m) +
                Math.Max(elapsedSeconds ?? 0, 0) / 3600m,
                2),
            IsApprovedWfh = isApprovedWfh,
            Status = isApprovedWfh
                         ? sessions.Count > 0 ? AttendanceStatus.WorkFromHome : AttendanceStatus.Pending
                         : timeSheet?.Status ?? AttendanceStatus.Pending,
            TrackingMode = policy?.TrackingMode ?? LocationTrackingMode.None,
            PingIntervalMinutes = policy?.LocationPingIntervalMinutes,
            Sessions = sessions.Select(s => new TodaySessionDto
            {
                Id = s.Id,
                ConcurrencyToken = s.xmin.ToString(),
                CheckIn = s.CheckIn,
                CheckOut = s.CheckOut,
                TotalMinutes = s.TotalMinutes
            }).ToList()
        };

        await Send.OkAsync(response, ct);
    }
}