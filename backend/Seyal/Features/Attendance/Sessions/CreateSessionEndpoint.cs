using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class CreateSessionRequest
{
    public Guid EmployeeId { get; set; }
    public DateOnly Date { get; set; }

    /// <summary>Branch-local time on Date.</summary>
    public required TimeOnly CheckInTime { get; set; }

    /// <summary>Branch-local checkout time; omit for an open session.</summary>
    public TimeOnly? CheckOutTime { get; set; }

    /// <summary>Checkout date, defaulting to Date. Supply explicitly for overnight sessions.</summary>
    public DateOnly? CheckOutDate { get; set; }

    public string Reason { get; set; } = string.Empty;
}

public class CreateSessionValidator : Validator<CreateSessionRequest>
{
    public CreateSessionValidator()
    {
        RuleFor(x => x.Date).NotEmpty();
        RuleFor(x => x.CheckOutDate)
            .Must((r, date) => date == null || (r.CheckOutTime.HasValue && date >= r.Date))
            .WithMessage("CheckOutDate requires CheckOutTime and cannot precede Date.");
        RuleFor(x => x.CheckOutTime)
            .Must((r, time) => time == null ||
                               (r.CheckOutDate ?? r.Date).ToDateTime(time.Value) >
                               r.Date.ToDateTime(r.CheckInTime))
            .WithMessage("CheckOut must follow CheckIn.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}

public class CreateSessionEndpoint(AppDbContext dbContext,
                                   ICurrentUserService currentUser,
                                   IAuditLoggerService auditLogger,
                                   ITimezoneService tzService,
                                   IAttendanceTimesheetSyncService timesheetSync,
                                   IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<CreateSessionRequest, SessionResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<SessionResponse>(201));
        Post("attendance/sessions");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateSessionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await employeeAssignmentService.LockAsync(currentUser.OrganizationId!.Value, req.EmployeeId, ct);
        var employee = await dbContext.Employees.Include(e => e.Shift).Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                                      .FirstOrDefaultAsync(e => e.Id == req.EmployeeId, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceManage);
        var isSupervisor = employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId);

        if (!SessionAccess.ActorAllowed(hasManagePermission, isSupervisor))
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var localCheckIn = req.Date.ToDateTime(req.CheckInTime);
        DateTime? localCheckOut = req.CheckOutTime.HasValue
                                      ? (req.CheckOutDate ?? req.Date).ToDateTime(req.CheckOutTime.Value)
                                      : null;
        var assignment =
            await employeeAssignmentService.ResolveAsync(
                currentUser.OrganizationId!.Value,
                req.EmployeeId,
                req.Date,
                ct) ??
            throw new ApiException(409, "Employee has no assignment on this date.");
        currentUser.EnsureScope(
            AppPermissions.AttendanceManage,
            assignment.BranchId,
            assignment.DepartmentId,
            req.EmployeeId == currentUser.EmployeeId);
        employee.AssignmentDateOverride = req.Date;
        var tzInfo =
            await tzService.GetEffectiveTimezoneAsync(currentUser.OrganizationId!.Value, employee.BranchId, ct);

        if (!TryConvertBranchLocalTime(localCheckIn, tzInfo, out var checkInUtc, out var timeError))
        {
            AddError(r => r.CheckInTime, timeError);
            ThrowIfAnyErrors();
        }

        DateTime? checkOutUtc = null;

        if (localCheckOut.HasValue)
        {
            if (!TryConvertBranchLocalTime(localCheckOut.Value, tzInfo, out var convertedCheckOutUtc, out timeError))
            {
                AddError(r => r.CheckOutTime, timeError);
                ThrowIfAnyErrors();
            }

            checkOutUtc = convertedCheckOutUtc;
        }

        var hasOverlap = await dbContext.AttendanceSessions
                                        .Managed(currentUser, true).AnyAsync(
                                            s => s.EmployeeId == req.EmployeeId &&
                                                 s.DeletedAt == null &&
                                                 (checkOutUtc == null || s.CheckIn < checkOutUtc.Value) &&
                                                 (s.CheckOut == null || s.CheckOut.Value > checkInUtc),
                                            ct);

        if (hasOverlap)
            throw new ApiException(409, "The specified punch session overlaps with an existing session.");

        var session = new AttendanceSession
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            EmployeeId = req.EmployeeId,
            Date = req.Date,
            CheckIn = checkInUtc,
            CheckOut = checkOutUtc,
            TotalMinutes = checkOutUtc.HasValue ? (int)(checkOutUtc.Value - checkInUtc).TotalMinutes : null
        };
        dbContext.AttendanceSessions.Add(session);
        auditLogger.LogAction<AttendanceSession>(
            session.Id,
            AuditActionType.Custom,
            $"Manual punch added. CheckIn: {localCheckIn}, CheckOut: {localCheckOut}. Date: {req.Date}",
            new
            {
                req.Reason,
                CheckInLocal = localCheckIn,
                CheckOutLocal = localCheckOut,
                CheckInUtc = session.CheckIn,
                CheckOutUtc = session.CheckOut,
                req.Date,
                Timezone = tzInfo.Id
            });
        session.Timezone = tzInfo.Id;
        await timesheetSync.RecalculateDailyTimesheetAsync(
            currentUser.OrganizationId!.Value,
            session.EmployeeId,
            session.Date,
            ct);
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await new ManualPunchCreatedEvent
        {
            OrganizationId = session.OrganizationId,
            BranchId = session.BranchId,
            EmployeeId = session.EmployeeId,
            SessionId = session.Id,
            Date = session.Date,
            CheckIn = session.CheckIn,
            CheckOut = session.CheckOut
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var responseDto = await dbContext.AttendanceSessions.AsNoTracking()
                                         .Where(e => e.Id == session.Id)
                                         .Select(SessionResponse.Projection)
                                         .SingleAsync(ct);
        await SessionAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [responseDto], ct);

        await Send.CreatedAtAsync<GetSessionEndpoint>(new { id = session.Id }, responseDto, cancellation: ct);
    }

    private static bool TryConvertBranchLocalTime(DateTime localTime,
                                                  TimeZoneInfo timezone,
                                                  out DateTime utcTime,
                                                  out string error)
    {
        localTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);

        if (timezone.IsInvalidTime(localTime))
        {
            utcTime = default;
            error = "This local time does not exist because of a daylight-saving time transition.";

            return false;
        }

        if (timezone.IsAmbiguousTime(localTime))
        {
            utcTime = default;
            error = "This local time is ambiguous because of a daylight-saving time transition.";

            return false;
        }

        utcTime = TimeZoneInfo.ConvertTimeToUtc(localTime, timezone);
        error = string.Empty;

        return true;
    }
}