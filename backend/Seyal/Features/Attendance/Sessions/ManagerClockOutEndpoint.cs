using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class ManagerClockOutRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    /// <summary>Optional branch-local checkout time; omit to clock out at the current UTC instant.</summary>
    public TimeOnly? CheckOutTime { get; set; }

    /// <summary>Optional checkout date, defaulting to session.Date. Supply explicitly for overnight sessions.</summary>
    public DateOnly? CheckOutDate { get; set; }
}

public class ManagerClockOutValidator : Validator<ManagerClockOutRequest>
{
    public ManagerClockOutValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.CheckOutDate)
            .Must((r, d) => d == null || r.CheckOutTime.HasValue)
            .WithMessage("CheckOutDate requires CheckOutTime.");
    }
}

public class ManagerClockOutEndpoint(AppDbContext dbContext,
                                     ICurrentUserService currentUser,
                                     TimeProvider timeProvider,
                                     IAuditLoggerService auditLogger,
                                     ITimezoneService tzService,
                                     IAttendanceTimesheetSyncService timesheetSync,
                                     ILocationTelemetryService telemetryService,
                                     IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<ManagerClockOutRequest, SessionResponse>
{
    public override void Configure()
    {
        Post("attendance/sessions/{id}/clock-out");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(ManagerClockOutRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        var sessionSummary = await dbContext.AttendanceSessions
                                            .AuthorizeScope(currentUser, AppPermissions.AttendanceManage, false, true)
                                            .Where(s => s.Id == req.Id)
                                            .Select(s => new
                                                { s.EmployeeId, s.OrganizationId, s.DeletedAt, s.CheckOut })
                                            .SingleOrDefaultAsync(ct);

        if (sessionSummary == null || sessionSummary.DeletedAt != null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (sessionSummary.EmployeeId == currentUser.EmployeeId)
        {
            throw new ApiException(
                403,
                "You cannot clock out your own session via the manager endpoint. Use the personal clock-out endpoint.");
        }

        await employeeAssignmentService.LockAsync(sessionSummary.OrganizationId, sessionSummary.EmployeeId, ct);

        var session = await dbContext.AttendanceSessions
                                     .AuthorizeScope(currentUser, AppPermissions.AttendanceManage, false, true)
                                     .Include(s => s.Employee).ThenInclude(e => e.Supervisors)
                                     .FirstOrDefaultAsync(s => s.Id == req.Id, ct);

        if (session == null || session.DeletedAt != null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceManage);
        var isSupervisor =
            session.Employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId && s.DeletedAt == null);

        if (!SessionAccess.ActorAllowed(hasManagePermission, isSupervisor))
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        if (session.CheckOut != null)
            throw new ApiException(409, "The attendance session is already clocked out.");

        dbContext.RequireVersion(session, req.IfMatch);

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        DateTime checkOutUtc;

        TimeZoneInfo tzInfo;

        if (!string.IsNullOrWhiteSpace(session.Timezone))
        {
            try
            {
                tzInfo = TimeZoneInfo.FindSystemTimeZoneById(session.Timezone);
            }
            catch (TimeZoneNotFoundException)
            {
                tzInfo = await tzService.GetEffectiveTimezoneAsync(session.OrganizationId, session.BranchId, ct);
            }
        }
        else
            tzInfo = await tzService.GetEffectiveTimezoneAsync(session.OrganizationId, session.BranchId, ct);

        if (req.CheckOutTime.HasValue)
        {
            var checkoutDate = req.CheckOutDate ?? session.Date;

            if (checkoutDate < session.Date)
            {
                AddError(r => r.CheckOutDate, "CheckOutDate cannot precede the session Date.");
                ThrowIfAnyErrors();
            }

            var localCheckOut = checkoutDate.ToDateTime(req.CheckOutTime.Value);

            if (!TryConvertBranchLocalTime(localCheckOut, tzInfo, out var convertedCheckOutUtc, out var timeError))
            {
                AddError(r => r.CheckOutTime, timeError);
                ThrowIfAnyErrors();
            }

            if (convertedCheckOutUtc > nowUtc)
            {
                AddError(r => r.CheckOutTime, "CheckOut cannot be in the future.");
                ThrowIfAnyErrors();
            }

            if (convertedCheckOutUtc <= session.CheckIn)
            {
                AddError(r => r.CheckOutTime, "CheckOut must follow CheckIn.");
                ThrowIfAnyErrors();
            }

            checkOutUtc = convertedCheckOutUtc;
        }
        else
        {
            if (nowUtc <= session.CheckIn)
                throw new ApiException(400, "Cannot clock out before or at CheckIn.");

            var assignment = await employeeAssignmentService.ResolveAsync(
                                 session.OrganizationId,
                                 session.EmployeeId,
                                 session.Date,
                                 ct);
            var maxOpenMinutes = assignment?.Shift != null
                                     ? ShiftScheduleRules.Resolve(assignment.Shift, session.Date).MaximumOpenMinutes
                                     : 1440;

            var elapsedMinutes = (nowUtc - session.CheckIn).TotalMinutes;

            if (elapsedMinutes > maxOpenMinutes)
            {
                throw new ApiException(
                    400,
                    $"The session has been open for {Math.Round(elapsedMinutes)} minutes, which exceeds the maximum allowable open duration of {maxOpenMinutes} minutes. Please specify an explicit checkout time.");
            }

            checkOutUtc = nowUtc;
        }

        var hasOverlap = await dbContext.AttendanceSessions.AnyAsync(
                             s => s.EmployeeId == session.EmployeeId &&
                                  s.Id != session.Id &&
                                  s.DeletedAt == null &&
                                  s.CheckIn < checkOutUtc &&
                                  (s.CheckOut == null || s.CheckOut.Value > session.CheckIn),
                             ct);

        if (hasOverlap)
            throw new ApiException(409, "The specified punch session overlaps with an existing session.");

        session.CheckOut = checkOutUtc;
        session.TotalMinutes = (int)(checkOutUtc - session.CheckIn).TotalMinutes;
        session.CheckOutLocation = null;

        // Perform timesheet recalculation BEFORE touching Redis pings
        await timesheetSync.RecalculateDailyTimesheetAsync(
            session.OrganizationId,
            session.EmployeeId,
            session.Date,
            ct);

        auditLogger.LogAction<AttendanceSession>(
            session.Id,
            AuditActionType.Custom,
            $"Manager clock-out. Session: {session.Id}, CheckIn: {session.CheckIn}, CheckOut: {session.CheckOut}. Date: {session.Date}",
            new
            {
                req.Reason,
                CheckInUtc = session.CheckIn,
                CheckOutUtc = session.CheckOut,
                CheckOutLocal = req.CheckOutTime.HasValue
                                    ? (DateTime?)(req.CheckOutDate ?? session.Date).ToDateTime(req.CheckOutTime.Value)
                                    : null,
                session.Date,
                Timezone = tzInfo.Id,
                session.TotalMinutes,
                IsBackdated = req.CheckOutTime.HasValue
            });

        List<RoutePingRecord>? pings = null;

        try
        {
            pings = await telemetryService.GetAndClearSessionPingsAsync(session.Id);

            if (pings.Count > 0)
            {
                var validPings = pings.Where(p => p.RecordedAt >= session.CheckIn && p.RecordedAt <= checkOutUtc)
                                      .ToList();

                if (validPings.Count > 0)
                {
                    session.RoutePings.AddRange(validPings);
                    session.RoutePings = session.RoutePings.OrderBy(p => p.RecordedAt).ToList();
                }
            }

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            if (pings is { Count: > 0 })
            {
                try
                {
                    await telemetryService.TrackLocationPingsAsync(session.Id, pings);
                }
                catch
                {
                    // Suppress telemetry restoration error so the primary exception surfaces cleanly
                }
            }

            throw;
        }

        await telemetryService.RemoveActiveSessionAsync(session.Id);

        await new ManualPunchUpdatedEvent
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

        await Send.OkAsync(responseDto, ct);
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