using System.Text.Json.Serialization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

[JsonConverter(typeof(JsonStringEnumConverter<BackfillAttendanceStatus>))]
public enum BackfillAttendanceStatus
{
    Present,
    Late,
    WorkFromHome,
    Absent,
    Holiday,
    RestDay,
    Leave
}

[JsonConverter(typeof(JsonStringEnumConverter<BackfillConflictBehavior>))]
public enum BackfillConflictBehavior
{
    Skip,
    Override
}

[BatchLimits(500)]
public sealed class BackfillAttendanceRequest
{
    public Guid EmployeeId { get; set; }
    public BackfillConflictBehavior OnConflict { get; set; } = BackfillConflictBehavior.Skip;
    public List<BackfillDayInput> Days { get; set; } = [];
}

public sealed class BackfillDayInput
{
    public DateOnly Date { get; set; }
    public BackfillAttendanceStatus Status { get; set; }
    public LeaveType? LeaveType { get; set; }
    public bool IsHalfDay { get; set; }
    public string? Reason { get; set; }
}

public sealed class BackfillAttendanceResponse
{
    public int TotalProcessed { get; set; }
    public List<BackfillDaySuccess> Successful { get; set; } = [];
    public List<BackfillDaySkipped> Skipped { get; set; } = [];
    public List<BackfillDayFailure> Failed { get; set; } = [];
}

public sealed class BackfillDaySuccess
{
    public int Index { get; set; }
    public DateOnly Date { get; set; }
    public int Status { get; set; }
    public Guid? TimeSheetId { get; set; }
    public Guid? SessionId { get; set; }
    public Guid? LeaveRequestId { get; set; }
    public string? ConcurrencyToken { get; set; }
}

public sealed class BackfillDaySkipped
{
    public int Index { get; set; }
    public DateOnly Date { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public sealed class BackfillDayFailure
{
    public int Index { get; set; }
    public DateOnly Date { get; set; }
    public int Status { get; set; }
    public Dictionary<string, string[]> Errors { get; set; } = [];
}

public sealed class BackfillAttendanceValidator : Validator<BackfillAttendanceRequest>
{
    public BackfillAttendanceValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.OnConflict).IsInEnum();
        RuleFor(x => x.Days)
            .NotEmpty().WithMessage("At least one day is required.")
            .Must(d => d.Count <= 500).WithMessage("Maximum 500 days per request.")
            .Must(d => d.Select(x => x.Date).Distinct().Count() == d.Count)
            .WithMessage("Duplicate dates are not allowed in the same request.");

        RuleForEach(x => x.Days).ChildRules(day =>
        {
            day.RuleFor(d => d.Date).NotEmpty();
            day.RuleFor(d => d.Status).IsInEnum();

            day.RuleFor(d => d.LeaveType)
               .NotNull().When(d => d.Status == BackfillAttendanceStatus.Leave)
               .WithMessage("LeaveType is required when Status is Leave.");

            day.RuleFor(d => d.LeaveType)
               .IsInEnum().When(d => d.LeaveType.HasValue);

            day.RuleFor(d => d.LeaveType)
               .Null().When(d => d.Status != BackfillAttendanceStatus.Leave)
               .WithMessage("LeaveType is only valid when Status is Leave.");

            day.RuleFor(d => d.IsHalfDay)
               .Equal(false)
               .When(d => d.Status is BackfillAttendanceStatus.Absent or
                                      BackfillAttendanceStatus.Holiday or
                                      BackfillAttendanceStatus.RestDay)
               .WithMessage("IsHalfDay is not valid for Absent, Holiday, or RestDay.");

            day.RuleFor(d => d.Reason).MaximumLength(1024);
        });
    }
}

public sealed class BackfillAttendanceEndpoint(AppDbContext dbContext,
                                               ICurrentUserService currentUser,
                                               IEmployeeAssignmentService assignments,
                                               ITimezoneService timezoneService,
                                               RequestDayAllocationService dayAllocations,
                                               TimeProvider clock)
    : Endpoint<BackfillAttendanceRequest, BackfillAttendanceResponse>
{
    public override void Configure()
    {
        Post("attendance/backfill/batch");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(BackfillAttendanceRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var employee = await dbContext.Employees.AsNoTracking()
                                      .Where(e => e.Id == req.EmployeeId)
                                      .Select(e => new { e.Id, e.JoinedAt, e.ExitDate })
                                      .SingleOrDefaultAsync(ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var attendancePolicies = await dbContext.AttendancePolicies.AsNoTracking()
                                                .Where(p => p.OrganizationId == organizationId)
                                                .ToListAsync(ct);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, req.EmployeeId, ct);

        var response = new BackfillAttendanceResponse { TotalProcessed = req.Days.Count };
        var batchShadow = new BatchOperationResponse();

        // Process in deterministic date order while keeping original request indices for reporting.
        var orderedDays = req.Days.Select((Day, Index) => (Day, Index))
                             .OrderBy(x => x.Day.Date)
                             .ToList();

        foreach (var (day, index) in orderedDays)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, batchShadow, index, ct);

            try
            {
                if (day.Date < employee.JoinedAt || (employee.ExitDate.HasValue && day.Date > employee.ExitDate.Value))
                    throw new ApiException(409, "Date is outside the employee's employment period.", "Date");

                var assignment = await assignments.ResolveAsync(organizationId, req.EmployeeId, day.Date, ct) ??
                                 throw new ApiException(409, "Employee has no assignment on this date.", "Date");

                if (!currentUser.CanAccess(
                        AppPermissions.AttendanceManage,
                        assignment.BranchId,
                        assignment.DepartmentId))
                {
                    throw new ApiException(
                        403,
                        "You do not have attendance management permission for this employee's branch or department on this date.",
                        "Scope");
                }

                var needsLeaveAuth = day.Status == BackfillAttendanceStatus.Leave;

                if (needsLeaveAuth && !CanManageLeave(assignment.BranchId, assignment.DepartmentId))
                {
                    throw new ApiException(
                        403,
                        "Leave management or approval permission is required to backfill leave.",
                        "Scope");
                }

                // Compute policy-based punch window before conflict checks so overlapping sessions are detected accurately.
                (DateTime CheckInUtc, DateTime CheckOutUtc, int TotalMinutes, string TimezoneId)? punchWindow = null;

                if (day.Status is BackfillAttendanceStatus.Present or
                                  BackfillAttendanceStatus.Late or
                                  BackfillAttendanceStatus.WorkFromHome)
                {
                    var tz = await timezoneService.GetEffectiveTimezoneAsync(organizationId, assignment.BranchId, ct);
                    var policy = attendancePolicies.FirstOrDefault(p => p.BranchId == assignment.BranchId) ??
                                 attendancePolicies.FirstOrDefault(p => p.BranchId == null);
                    punchWindow = ComputePolicyWindow(day, assignment.Shift, policy, tz);
                }

                var existingSheets = await dbContext.TimeSheets
                                                    .IgnoreQueryFilters(["SoftDelete"])
                                                    .Where(t => t.EmployeeId == req.EmployeeId && t.Date == day.Date)
                                                    .ToListAsync(ct);
                var activeSheet = existingSheets.SingleOrDefault(t => t.DeletedAt == null);

                var existingSessions = await dbContext.AttendanceSessions
                                                      .Where(s => s.EmployeeId == req.EmployeeId &&
                                                                  (s.Date == day.Date ||
                                                                   (punchWindow.HasValue &&
                                                                    s.CheckIn < punchWindow.Value.CheckOutUtc &&
                                                                    (s.CheckOut == null ||
                                                                     s.CheckOut.Value > punchWindow.Value.CheckInUtc))))
                                                      .ToListAsync(ct);

                var overlappingLeaves = await dbContext.LeaveRequests
                                                       .Where(l => l.EmployeeId == req.EmployeeId &&
                                                                   l.Status != RequestStatus.Rejected &&
                                                                   l.Status != RequestStatus.Cancelled &&
                                                                   l.StartDate <= day.Date &&
                                                                   l.EndDate >= day.Date)
                                                       .ToListAsync(ct);

                var overlappingWfhs = await dbContext.WfhRequests
                                                     .Include(w => w.Allocations).ThenInclude(a => a.Balance)
                                                     .Where(w => w.EmployeeId == req.EmployeeId &&
                                                                 w.Status != RequestStatus.Rejected &&
                                                                 w.Status != RequestStatus.Cancelled &&
                                                                 w.StartDate <= day.Date &&
                                                                 w.EndDate >= day.Date)
                                                     .ToListAsync(ct);

                var hasConflict = activeSheet != null ||
                                  existingSessions.Count > 0 ||
                                  overlappingLeaves.Count > 0 ||
                                  overlappingWfhs.Count > 0;

                if (hasConflict && req.OnConflict == BackfillConflictBehavior.Skip)
                {
                    response.Skipped.Add(
                        new()
                        {
                            Index = index,
                            Date = day.Date,
                            Reason = "Existing attendance, leave, or WFH record found."
                        });

                    continue;
                }

                var nowUtc = clock.GetUtcNow().UtcDateTime;

                if (hasConflict)
                {
                    if (overlappingLeaves.Any(l => l.StartDate != day.Date || l.EndDate != day.Date))
                    {
                        throw new ApiException(
                            409,
                            "Cannot override a multi-day leave request covering this date.",
                            "Date");
                    }

                    if (overlappingWfhs.Any(w => w.StartDate != day.Date || w.EndDate != day.Date))
                    {
                        throw new ApiException(
                            409,
                            "Cannot override a multi-day WFH request covering this date.",
                            "Date");
                    }

                    if (overlappingLeaves.Count > 0 && !CanManageLeave(assignment.BranchId, assignment.DepartmentId))
                    {
                        throw new ApiException(
                            403,
                            "Leave management or approval permission is required to override an existing leave request.",
                            "Scope");
                    }

                    // Only soft-delete sessions belonging to this date; adjacent-date overlaps are left to AttendanceSessionIntegrity to reject.
                    foreach (var s in existingSessions.Where(s => s.Date == day.Date))
                        dbContext.AttendanceSessions.Remove(s);

                    foreach (var leave in overlappingLeaves)
                        await CancelExistingLeaveAsync(leave, nowUtc, ct);

                    foreach (var wfh in overlappingWfhs)
                        CancelExistingWfh(wfh, nowUtc);
                }

                Guid? timeSheetId = null;
                Guid? sessionId = null;
                Guid? leaveRequestId = null;
                string? concurrencyToken = null;
                var wasCreated = true;

                if (day.Status == BackfillAttendanceStatus.Leave)
                {
                    // Leave out TimeSheet on Leave days; soft-delete any existing active sheet on Override.
                    if (activeSheet != null)
                        dbContext.TimeSheets.Remove(activeSheet);

                    var allocations = await dayAllocations.CalculateAsync(
                                          organizationId,
                                          req.EmployeeId,
                                          day.Date,
                                          day.Date,
                                          day.IsHalfDay,
                                          day.LeaveType,
                                          ct);
                    var totalDays = allocations.Sum(a => a.Days);

                    if (totalDays <= 0m)
                    {
                        throw new ApiException(
                            400,
                            "Selected date has no chargeable working days for leave.",
                            "Date");
                    }

                    var leaveRequest = new LeaveRequest
                    {
                        OrganizationId = organizationId,
                        EmployeeId = req.EmployeeId,
                        StartDate = day.Date,
                        EndDate = day.Date,
                        TotalDays = totalDays,
                        Type = day.LeaveType!.Value,
                        Status = RequestStatus.Approved,
                        Reason = string.IsNullOrWhiteSpace(day.Reason) ? "Attendance backfill" : day.Reason.Trim(),
                        ApprovedById = currentUser.EmployeeId,
                        ApprovedAt = nowUtc
                    };

                    foreach (var alloc in allocations)
                        alloc.LeaveRequestId = leaveRequest.Id;

                    dbContext.LeaveRequests.Add(leaveRequest);
                    dbContext.RequestDayAllocations.AddRange(allocations);
                    leaveRequestId = leaveRequest.Id;
                }
                else
                {
                    var targetStatus = day.Status switch
                    {
                        BackfillAttendanceStatus.Present => AttendanceStatus.Present,
                        BackfillAttendanceStatus.Late => AttendanceStatus.Late,
                        BackfillAttendanceStatus.WorkFromHome => AttendanceStatus.WorkFromHome,
                        BackfillAttendanceStatus.Absent => AttendanceStatus.Absent,
                        BackfillAttendanceStatus.Holiday => AttendanceStatus.Holiday,
                        BackfillAttendanceStatus.RestDay => AttendanceStatus.RestDay,
                        _ => throw new ArgumentOutOfRangeException()
                    };

                    var hours = 0m;

                    if (punchWindow is { } window)
                    {
                        var session = new AttendanceSession
                        {
                            OrganizationId = organizationId,
                            EmployeeId = req.EmployeeId,
                            Date = day.Date,
                            Timezone = window.TimezoneId,
                            CheckIn = window.CheckInUtc,
                            CheckOut = window.CheckOutUtc,
                            TotalMinutes = window.TotalMinutes
                        };
                        dbContext.AttendanceSessions.Add(session);
                        sessionId = session.Id;
                        hours = Math.Round(window.TotalMinutes / 60m, 2);
                    }

                    // Reuse/restore existing TimeSheet due to unfiltered unique index on (OrganizationId, EmployeeId, Date).
                    var sheet = existingSheets.FirstOrDefault();

                    if (sheet == null)
                    {
                        sheet = new()
                        {
                            OrganizationId = organizationId,
                            EmployeeId = req.EmployeeId,
                            Date = day.Date
                        };
                        dbContext.TimeSheets.Add(sheet);
                    }
                    else
                        wasCreated = false;

                    sheet.DeletedAt = null;
                    sheet.Status = targetStatus;
                    sheet.HoursWorked = hours;
                    sheet.HoursObserved = hours;
                    timeSheetId = sheet.Id;

                    // SaveChanges populates xmin for concurrency token.
                    if (!await itemSavepoint.SaveAsync(ct))
                    {
                        CopySavepointFailure(batchShadow, response, index, day.Date);

                        continue;
                    }

                    concurrencyToken = sheet.xmin.ToString();
                    response.Successful.Add(
                        new()
                        {
                            Index = index,
                            Date = day.Date,
                            Status = wasCreated ? 201 : 200,
                            TimeSheetId = timeSheetId,
                            SessionId = sessionId,
                            LeaveRequestId = leaveRequestId,
                            ConcurrencyToken = concurrencyToken
                        });

                    continue;
                }

                if (!await itemSavepoint.SaveAsync(ct))
                {
                    CopySavepointFailure(batchShadow, response, index, day.Date);

                    continue;
                }

                response.Successful.Add(
                    new()
                    {
                        Index = index,
                        Date = day.Date,
                        Status = 201,
                        TimeSheetId = timeSheetId,
                        SessionId = sessionId,
                        LeaveRequestId = leaveRequestId,
                        ConcurrencyToken = concurrencyToken
                    });
            }
            catch (ApiException ex)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = index,
                        Date = day.Date,
                        Status = ex.StatusCode,
                        Errors = new() { [ex.PropertyName ?? "Day"] = [ex.Message] }
                    });
            }
        }

        await transaction.CommitAsync(ct);

        response.Successful = [.. response.Successful.OrderBy(x => x.Index)];
        response.Skipped = [.. response.Skipped.OrderBy(x => x.Index)];
        response.Failed = [.. response.Failed.OrderBy(x => x.Index)];

        await Send.ResponseAsync(response, 207, ct);
    }

    private bool CanManageLeave(Guid branchId, Guid? departmentId)
        => currentUser.CanAccess(AppPermissions.LeavesManage, branchId, departmentId) ||
           currentUser.CanAccess(AppPermissions.LeavesApprove, branchId, departmentId);

    private async Task CancelExistingLeaveAsync(LeaveRequest leave, DateTime nowUtc, CancellationToken ct)
    {
        var priorStatus = leave.Status;
        leave.Status = RequestStatus.Cancelled;
        leave.CancelledAt = nowUtc;

        // Pending leaves with ApprovalRounds have PendingDays released by ApprovalLifecyclePreparation.PrepareAsync.
        // Approved leaves only refund LeaveBalance if a Debit transaction was actually recorded for them.
        if (priorStatus == RequestStatus.Approved && leave.Type != LeaveType.Unpaid)
        {
            var hadDebit = await dbContext.LeaveTransactions
                                          .AnyAsync(
                                              t => t.ReferenceId == leave.Id &&
                                                   t.EmployeeId == leave.EmployeeId &&
                                                   t.Type == LeaveTransactionType.Debit,
                                              ct);

            if (hadDebit)
            {
                var balance = await dbContext.LeaveBalances
                                             .SingleOrDefaultAsync(
                                                 b => b.EmployeeId == leave.EmployeeId &&
                                                      b.LeaveType == leave.Type,
                                                 ct);

                if (balance == null)
                {
                    balance = new()
                    {
                        OrganizationId = leave.OrganizationId,
                        EmployeeId = leave.EmployeeId,
                        LeaveType = leave.Type
                    };
                    dbContext.LeaveBalances.Add(balance);
                }

                balance.Balance += leave.TotalDays;
                dbContext.LeaveTransactions.Add(
                    new()
                    {
                        OrganizationId = leave.OrganizationId,
                        EmployeeId = leave.EmployeeId,
                        LeaveType = leave.Type,
                        Type = LeaveTransactionType.Reversal,
                        Change = leave.TotalDays,
                        ReferenceId = leave.Id,
                        AttributionDate = leave.StartDate,
                        Note = "Cancelled via attendance backfill override"
                    });
            }
        }
    }

    private static void CancelExistingWfh(WfhRequest wfh, DateTime nowUtc)
    {
        var priorStatus = wfh.Status;

        foreach (var group in wfh.Allocations.GroupBy(a => a.WfhBalanceId))
        {
            var balance = group.First().Balance;
            var days = group.Sum(a => a.Days);

            if (priorStatus == RequestStatus.Pending)
                balance.PendingDays = Math.Max(0m, balance.PendingDays - days);
            else if (priorStatus == RequestStatus.Approved)
                balance.UsedDays = Math.Max(0m, balance.UsedDays - days);
        }

        wfh.Status = RequestStatus.Cancelled;
        wfh.CancelledAt = nowUtc;
    }

    private static (DateTime CheckInUtc, DateTime CheckOutUtc, int TotalMinutes, string TimezoneId) ComputePolicyWindow(
        BackfillDayInput day,
        Shift? shift,
        AttendancePolicy? policy,
        TimeZoneInfo timezone)
    {
        var version = shift == null ? null : ShiftScheduleRules.Resolve(shift, day.Date);
        var defaultStart = new TimeOnly(9, 0);
        DateTime localStart;
        decimal? shiftSpanHours = null;

        if (version is { IsFlexibleHours: false })
        {
            if (version.WorkingPeriods.Count > 0)
            {
                var first = version.WorkingPeriods[0];
                var last = version.WorkingPeriods[^1];
                localStart = day.Date.AddDays(first.StartDayOffset).ToDateTime(first.StartTime);
                var localShiftEnd = day.Date.AddDays(last.EndDayOffset).ToDateTime(last.EndTime);
                if (localShiftEnd > localStart)
                    shiftSpanHours = (decimal)(localShiftEnd - localStart).TotalHours;
            }
            else if (version.StartTime != version.EndTime)
            {
                localStart = day.Date.ToDateTime(version.StartTime);
                var endOffset = version.EndTime < version.StartTime ? 1 : 0;
                var localShiftEnd = day.Date.AddDays(endOffset).ToDateTime(version.EndTime);
                shiftSpanHours = (decimal)(localShiftEnd - localStart).TotalHours;
            }
            else
                localStart = day.Date.ToDateTime(defaultStart);
        }
        else
            localStart = day.Date.ToDateTime(defaultStart);

        if (day.Status == BackfillAttendanceStatus.Late)
        {
            var grace = shift?.GracePeriodMinutes ?? 0;
            localStart = localStart.AddMinutes(grace + 1);
        }

        decimal? expectedHours = version?.ExpectedMinutes is > 0
                                     ? version.ExpectedMinutes.Value / (day.IsHalfDay ? 120m : 60m)
                                     : null;

        var hours = day.IsHalfDay
                        ? policy?.HalfDayHours ?? expectedHours ?? 4m
                        : policy?.FullDayHours ?? expectedHours ?? shiftSpanHours ?? 8m;

        var totalMinutes = Math.Clamp((int)Math.Round(hours * 60m, MidpointRounding.AwayFromZero), 1, 1440);
        var localEnd = localStart.AddMinutes(totalMinutes);

        localStart = DateTime.SpecifyKind(localStart, DateTimeKind.Unspecified);
        localEnd = DateTime.SpecifyKind(localEnd, DateTimeKind.Unspecified);

        if (timezone.IsInvalidTime(localStart) || timezone.IsInvalidTime(localEnd))
        {
            throw new ApiException(
                400,
                "Computed policy punch time falls in a daylight-saving time gap.",
                "Date");
        }

        var checkInUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, timezone);
        var checkOutUtc = TimeZoneInfo.ConvertTimeToUtc(localEnd, timezone);

        if (checkOutUtc <= checkInUtc)
            throw new ApiException(400, "Computed checkout time must follow check-in time.", "Date");

        return (checkInUtc, checkOutUtc, totalMinutes, timezone.Id);
    }

    private static void CopySavepointFailure(BatchOperationResponse batchShadow,
                                             BackfillAttendanceResponse response,
                                             int index,
                                             DateOnly date)
    {
        var failure = batchShadow.Failed.LastOrDefault(f => f.Index == index);

        if (failure == null)
            return;

        batchShadow.Failed.Remove(failure);
        response.Failed.Add(
            new()
            {
                Index = index,
                Date = date,
                Status = failure.Status,
                Errors = failure.Errors
            });
    }
}