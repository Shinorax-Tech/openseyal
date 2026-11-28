using FluentValidation;
using NetTopologySuite.Geometries;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class ClockInValidator : Validator<ClockInRequest>
{
    public ClockInValidator()
    {
        RuleFor(x => x.Lat).InclusiveBetween(-90, 90).When(x => x.Lat.HasValue);
        RuleFor(x => x.Lng).InclusiveBetween(-180, 180).When(x => x.Lng.HasValue);
        RuleFor(x => x).Must(x => x.Lat.HasValue == x.Lng.HasValue)
                       .WithMessage("Both Lat and Lng must be provided together.");
    }
}

public class ClockInResponse
{
    public Guid Id { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
    public DateTime CheckInTime { get; set; }
    public AttendanceStatus Status { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ClockInEndpoint(AppDbContext dbContext,
                             ICurrentUserService currentUser,
                             TimeProvider timeProvider,
                             ITimezoneService tzService,
                             IAttendanceTimesheetSyncService timesheetSync,
                             ILocationTelemetryService telemetryService,
                             IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<ClockInRequest, ClockInResponse, ClockInMapper>
{
    public override void Configure()
    {
        Post("attendance/sessions/me/clock-in");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(ClockInRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var employee = await dbContext.Employees.Include(e => e.Shift).Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                                      .FirstOrDefaultAsync(
                                          e => e.Id == currentUser.EmployeeId,
                                          ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var organizationId = currentUser.OrganizationId!.Value;
        await employeeAssignmentService.LockAsync(organizationId, employee.Id, ct);

        var activeSessionExists = await dbContext.AttendanceSessions
                                                 .AuthorizeScope(currentUser, "", true)
                                                 .AnyAsync(
                                                     s => s.EmployeeId == employee.Id && s.CheckOut == null,
                                                     ct);

        if (activeSessionExists)
            throw new ApiException(400, "You are already clocked in. Please clock out first.");

        var tzInfo = await tzService.GetEffectiveTimezoneAsync(organizationId, employee.BranchId, ct);
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tzInfo);
        var today = DateOnly.FromDateTime(localNow);
        var isApprovedWfh = await dbContext.WfhRequests.AnyAsync(
                                r => r.EmployeeId == employee.Id &&
                                     r.Status == RequestStatus.Approved &&
                                     r.StartDate <= today &&
                                     r.EndDate >= today,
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
                throw new ApiException(400, "Location is required by your attendance policy to clock in.");
        }

        var session =
            Map.ToEntity(req, today, nowUtc, currentUser.OrganizationId!.Value, currentUser.EmployeeId!.Value);
        session.Timezone = tzInfo.Id;
        dbContext.AttendanceSessions.Add(session);
        var timeSheet = await timesheetSync.RecalculateDailyTimesheetAsync(organizationId, employee.Id, today, ct);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await telemetryService.RegisterActiveSessionAsync(session.Id, nowUtc);

        var response = Map.FromEntity(session, timeSheet.Status);
        await Send.ResponseAsync(response, StatusCodes.Status200OK, ct);
    }
}

public sealed class ClockInMapper : Mapper<ClockInRequest, ClockInResponse, AttendanceSession>
{
    public AttendanceSession ToEntity(ClockInRequest r,
                                      DateOnly today,
                                      DateTime checkInUtc,
                                      Guid organizationId,
                                      Guid employeeId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            Date = today,
            CheckIn = checkInUtc,
            CheckInLocation = r is { Lng: not null, Lat: not null }
                                  ? new Point(r.Lng.Value, r.Lat.Value) { SRID = 4326 }
                                  : null
        };

    public ClockInResponse FromEntity(AttendanceSession session, AttendanceStatus status)
        => new()
        {
            Id = session.Id,
            ConcurrencyToken = session.xmin.ToString(),
            CheckInTime = session.CheckIn,
            Status = status,
            Message = "Clocked in successfully."
        };
}