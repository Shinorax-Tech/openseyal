using FluentValidation;
using NetTopologySuite.Geometries;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class ClockOutValidator : Validator<ClockOutRequest>
{
    public ClockOutValidator()
    {
        RuleFor(x => x.Lat).InclusiveBetween(-90, 90).When(x => x.Lat.HasValue);
        RuleFor(x => x.Lng).InclusiveBetween(-180, 180).When(x => x.Lng.HasValue);
        RuleFor(x => x).Must(x => x.Lat.HasValue == x.Lng.HasValue)
                       .WithMessage("Both Lat and Lng must be provided together.");
    }
}

public class ClockOutResponse
{
    public Guid Id { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
    public DateTime CheckOutTime { get; set; }
    public int SessionMinutes { get; set; }
    public decimal TotalHoursWorkedToday { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ClockOutEndpoint(AppDbContext dbContext,
                              ICurrentUserService currentUser,
                              TimeProvider timeProvider,
                              IAttendanceTimesheetSyncService timesheetSync,
                              ILocationTelemetryService telemetryService,
                              IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<ClockOutRequest, ClockOutResponse, ClockOutMapper>
{
    public override void Configure()
    {
        Post("attendance/sessions/me/clock-out");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(ClockOutRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await employeeAssignmentService.LockAsync(
            currentUser.OrganizationId!.Value,
            currentUser.EmployeeId!.Value,
            ct);
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var employee = await dbContext.Employees.Include(e => e.Shift).Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                                      .FirstOrDefaultAsync(e => e.Id == employeeId, ct);

        if (employee == null)
            throw new ApiException(400, "Employee record not found.");

        var activeSession = await dbContext.AttendanceSessions
                                           .AuthorizeScope(currentUser, "", true)
                                           .FirstOrDefaultAsync(
                                               s => s.EmployeeId == employeeId && s.CheckOut == null,
                                               ct);

        if (activeSession == null)
            throw new ApiException(400, "You are not currently clocked in.");

        dbContext.RequireVersion(activeSession, req.IfMatch);

        var sessionDate = activeSession.Date;
        employee.AssignmentDateOverride = sessionDate;
        var isApprovedWfh = await dbContext.WfhRequests.AnyAsync(
                                r => r.EmployeeId == employeeId &&
                                     r.Status == RequestStatus.Approved &&
                                     r.StartDate <= sessionDate &&
                                     r.EndDate >= sessionDate,
                                ct);

        var policy = await dbContext.AttendancePolicies.AsNoTracking()
                                    .Where(p => p.OrganizationId == organizationId &&
                                                (p.BranchId == employee.BranchId ||
                                                 p.BranchId == null))
                                    .OrderByDescending(p => p.BranchId != null)
                                    .FirstOrDefaultAsync(ct);

        if (!isApprovedWfh && policy?.TrackingMode is LocationTrackingMode.AtPunch or LocationTrackingMode.Continuous)
        {
            if (!req.Lat.HasValue || !req.Lng.HasValue)
                throw new ApiException(400, "Location is required by your attendance policy to clock out.");
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        Map.UpdateSession(req, activeSession, nowUtc);

        var timeSheet = await timesheetSync.RecalculateDailyTimesheetAsync(organizationId, employeeId, sessionDate, ct);
        var totalHoursWorked = timeSheet.HoursWorked;

        // Flush any pending background pings from Redis to PostgreSQL
        var pings = await telemetryService.GetAndClearSessionPingsAsync(activeSession.Id);

        if (pings.Count > 0)
        {
            activeSession.RoutePings.AddRange(pings);
            activeSession.RoutePings = activeSession.RoutePings.OrderBy(p => p.RecordedAt).ToList();
        }

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await telemetryService.RemoveActiveSessionAsync(activeSession.Id);

        var response = Map.FromEntity(activeSession, totalHoursWorked);
        await Send.ResponseAsync(response, StatusCodes.Status200OK, ct);
    }
}

public sealed class ClockOutMapper : Mapper<ClockOutRequest, ClockOutResponse, AttendanceSession>
{
    public AttendanceSession UpdateSession(ClockOutRequest r, AttendanceSession session, DateTime nowUtc)
    {
        session.CheckOut = nowUtc;
        session.TotalMinutes = (int)(nowUtc - session.CheckIn).TotalMinutes;
        session.CheckOutLocation =
            r.Lng.HasValue && r.Lat.HasValue ? new Point(r.Lng.Value, r.Lat.Value) { SRID = 4326 } : null;

        return session;
    }

    public ClockOutResponse FromEntity(AttendanceSession session, decimal totalHoursWorked)
        => new()
        {
            Id = session.Id,
            ConcurrencyToken = session.xmin.ToString(),
            CheckOutTime = session.CheckOut!.Value, SessionMinutes = session.TotalMinutes!.Value,
            TotalHoursWorkedToday = totalHoursWorked, Message = "Clocked out successfully."
        };
}