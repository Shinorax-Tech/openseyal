using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Resignations;

public enum ResignationAction
{
    Approve,
    Reject,
    Withdraw,
    ApproveWithdrawal,
    RejectWithdrawal
}

public static class ResignationWorkflow
{
    public static async Task<DateOnly> TodayAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var zone = await db.Organizations.Where(c => c.Id == db.CurrentOrganizationId).Select(c => c.Timezone)
                           .SingleAsync(ct);

        return DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(zone)).DateTime);
    }

    public static async Task<ResignationRequest> SubmitAsync(AppDbContext db,
                                                             ICurrentUserService user,
                                                             TimeProvider clock,
                                                             CreateMyResignationRequest input,
                                                             CancellationToken ct,
                                                             ITimezoneService timezone,
                                                             IAttendanceTimesheetSyncService timesheetSync)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ResignationIntegrity.LockEmployeeAsync(db, user.OrganizationId!.Value, user.EmployeeId!.Value, ct);
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == user.EmployeeId, ct) ??
                       throw new ApiException(404, "Employee not found.");

        if (employee.Status != EmployeeStatus.Active ||
            employee.ExitDate.HasValue ||
            await db.ResignationRequests.Active().AnyAsync(r => r.EmployeeId == employee.Id, ct) ||
            await db.EmployeeSeparations.AnyAsync(s => s.EmployeeId == employee.Id, ct))
            throw new ApiException(409, "Employee must be active with no existing exit or active resignation.");

        var today = await TodayAsync(db, clock, ct);

        if (input.RequestedLastWorkingDay < today)
            throw new ApiException(400, "Requested last working day cannot precede the notice date.");

        var branch = await db.EmployeeAssignments.Where(a => a.EmployeeId == employee.Id &&
                                                             a.CancelledAt == null &&
                                                             a.EffectiveFrom <= today &&
                                                             (a.EffectiveTo == null || today < a.EffectiveTo))
                             .Select(a => (Guid?)a.BranchId).SingleOrDefaultAsync(ct);

        if (branch == null)
            throw new ApiException(409, "An effective employee assignment is required.");

        var notice = await db.ResignationPolicies.Where(p => p.BranchId == branch || p.BranchId == null)
                             .OrderByDescending(p => p.BranchId.HasValue).Select(p => (int?)p.RequiredNoticeDays)
                             .FirstOrDefaultAsync(ct) ??
                     30;
        var request = new ResignationRequest
        {
            OrganizationId = user.OrganizationId.Value, EmployeeId = employee.Id, NoticeDate = today,
            RequestedLastWorkingDay = input.RequestedLastWorkingDay, NoticePeriodDaysRequired = notice,
            NoticePeriodDaysServed = input.RequestedLastWorkingDay.DayNumber - today.DayNumber,
            Reason = input.Reason.Trim(), EmployeeComments = input.EmployeeComments
        };

        db.ResignationWorkflowMutation = true;
        db.ResignationRequests.Add(request);
        await new ApprovalWorkflow(
            db,
            user,
            clock,
            timezone,
            timesheetSync).SubmitAsync(request, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await PublishAsync(
            request,
            request.Status == ResignationStatus.Pending
                ? new ResignationSubmittedEvent()
                : new ResignationApprovedEvent());

        return request;
    }

    public static async Task<ResignationRequest> WithdrawAsync(AppDbContext db,
                                                               ICurrentUserService user,
                                                               TimeProvider clock,
                                                               ITimezoneService timezone,
                                                               IAttendanceTimesheetSyncService timesheetSync,
                                                               WithdrawMyResignationRequest input,
                                                               CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.IfMatch) ||
            !ConcurrencyTokenHelper.TryParseHeader(input.IfMatch, out var token))
            throw new ApiException(400, "Invalid If-Match token.");

        if (input.Reason?.Length > 2000)
            throw new ApiException(400, "Reason cannot exceed 2000 characters.");

        var query = db.ResignationRequests.Where(r => r.EmployeeId == user.EmployeeId);
        var employeeId = await query.Where(r => r.Id == input.Id).Select(r => (Guid?)r.EmployeeId)
                                    .SingleOrDefaultAsync(ct);

        if (employeeId == null)
            throw new ApiException(404, "Resignation not found.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await ResignationIntegrity.LockEmployeeAsync(db, user.OrganizationId!.Value, employeeId.Value, ct);
        var request =
            await query.Include(r => r.Employee).Include(r => r.EmployeeSeparation)
                       .SingleOrDefaultAsync(r => r.Id == input.Id, ct) ??
            throw new ApiException(404, "Resignation not found.");

        if (request.xmin != token)
            throw new ApiException(412, "Resignation changed concurrently.");

        var cancelledLeaves = new List<LeaveRequest>();
        var cancelledWfh = new List<WfhRequest>();

        var notification = await ApplyActionAsync(
                               db,
                               user,
                               clock,
                               timezone,
                               timesheetSync,
                               request,
                               ResignationAction.Withdraw,
                               new() { Reason = input.Reason },
                               cancelledLeaves,
                               cancelledWfh,
                               ct);

        if (request.Status == ResignationStatus.WithdrawalPending)
        {
            await new ApprovalWorkflow(db, user, clock, timezone, timesheetSync).SubmitAsync(
                request,
                ct,
                purpose: ApprovalPurpose.Withdrawal);
        }
        db.Entry(request).Property(r => r.xmin).OriginalValue = token;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        foreach (var leave in cancelledLeaves)
        {
            await new LeaveCancelledEvent
            {
                OrganizationId = leave.OrganizationId, BranchId = leave.BranchId, EmployeeId = leave.EmployeeId,
                LeaveRequestId = leave.Id, StartDate = leave.StartDate, EndDate = leave.EndDate
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);
        }
        foreach (var wfh in cancelledWfh)
            await WfhEvents.PublishAsync(wfh);
        await PublishAsync(request, notification);

        return request;
    }

    internal static async Task<ResignationEvent> ApplyActionAsync(AppDbContext db,
                                                                  ICurrentUserService user,
                                                                  TimeProvider clock,
                                                                  ITimezoneService timezone,
                                                                  IAttendanceTimesheetSyncService timesheetSync,
                                                                  ResignationRequest request,
                                                                  ResignationAction action,
                                                                  ResignationTransitionInput input,
                                                                  List<LeaveRequest> cancelledLeaves,
                                                                  List<WfhRequest> cancelledWfh,
                                                                  CancellationToken ct)
    {
        var today = await TodayAsync(db, clock, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        db.ResignationWorkflowMutation = true;

        ResignationEvent notification;

        switch (action)
        {
            case ResignationAction.Approve:
                RequireStatus(request, ResignationStatus.Pending);

                if (request.Employee.Status != EmployeeStatus.Active ||
                    request.Employee.ExitDate.HasValue ||
                    await db.EmployeeSeparations.AnyAsync(s => s.EmployeeId == request.EmployeeId, ct))
                    throw new ApiException(409, "Employee already has a separation or is no longer active.");

                var exit = input.ApprovedLastWorkingDay ?? request.RequestedLastWorkingDay;

                if (exit < request.NoticeDate || exit < today)
                {
                    throw new ApiException(
                        400,
                        "Approved last working day cannot be in the past or before notice.");
                }

                request.ApprovedLastWorkingDay = exit;
                await CancelFutureRequestsAsync(
                    db,
                    user,
                    clock,
                    timezone,
                    timesheetSync,
                    request.EmployeeId,
                    exit,
                    cancelledLeaves,
                    cancelledWfh,
                    ct);
                request.Status = ResignationStatus.Approved;
                request.ApprovedLastWorkingDay = exit;
                request.NoticePeriodDaysServed = exit.DayNumber - request.NoticeDate.DayNumber;
                request.WaiveNoticeShortfall = input.WaiveNoticeShortfall;
                request.ApprovedById = user.EmployeeId;
                request.ApprovedAt = now;
                request.Employee.ExitDate = exit;
                request.EmployeeSeparation = new()
                {
                    OrganizationId = request.OrganizationId, EmployeeId = request.EmployeeId,
                    SeparationType = SeparationType.Resignation, NoticeDate = request.NoticeDate,
                    LastWorkingDay = exit, Reason = request.Reason, UpdatedById = user.EmployeeId
                };
                db.EmployeeSeparations.Add(request.EmployeeSeparation);

                notification = new ResignationApprovedEvent();

                break;
            case ResignationAction.Reject:
                RequireStatus(request, ResignationStatus.Pending);
                request.Status = ResignationStatus.Rejected;
                request.RejectedAt = now;
                request.RejectedById = user.EmployeeId;
                request.RejectedReason = input.Reason!.Trim();
                notification = new ResignationRejectedEvent();

                break;
            case ResignationAction.Withdraw:
                if (request.Status == ResignationStatus.Pending)
                {
                    request.Status = ResignationStatus.Withdrawn;
                    request.WithdrawnAt = now;
                    notification = new ResignationWithdrawnEvent();
                }
                else
                {
                    RequireStatus(request, ResignationStatus.Approved);
                    await RequireWithdrawalEligibleAsync(db, request, today, ct);
                    request.Status = ResignationStatus.WithdrawalPending;
                    request.WithdrawalRequestedAt = now;
                    request.WithdrawalReviewedById = null;
                    request.WithdrawalReviewedAt = null;
                    request.WithdrawalRejectedReason = null;
                    notification = new ResignationWithdrawalRequestedEvent();
                }
                request.WithdrawalReason = input.Reason;

                break;
            case ResignationAction.ApproveWithdrawal:
                RequireStatus(request, ResignationStatus.WithdrawalPending);
                await RequireWithdrawalEligibleAsync(db, request, today, ct);

                if (request.Employee.ExitDate != request.ApprovedLastWorkingDay)
                    throw new ApiException(409, "Employee exit date no longer matches the resignation.");

                request.Employee.ExitDate = null;

                db.EmployeeSeparations.Remove(request.EmployeeSeparation!);
                request.Status = ResignationStatus.Withdrawn;
                request.WithdrawnAt = now;
                request.WithdrawalReviewedById = user.EmployeeId;
                request.WithdrawalReviewedAt = now;
                notification = new ResignationWithdrawalApprovedEvent();

                break;
            case ResignationAction.RejectWithdrawal:
                RequireStatus(request, ResignationStatus.WithdrawalPending);
                request.Status = ResignationStatus.Approved;
                request.WithdrawalReviewedById = user.EmployeeId;
                request.WithdrawalReviewedAt = now;
                request.WithdrawalRejectedReason = input.Reason!.Trim();
                notification = new ResignationWithdrawalRejectedEvent();

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        return notification;
    }

    private static void RequireStatus(ResignationRequest request, ResignationStatus status)
    {
        if (request.Status != status)
            throw new ApiException(409, $"Resignation must be {status} for this action.");
    }

    private static async Task RequireWithdrawalEligibleAsync(AppDbContext db,
                                                             ResignationRequest request,
                                                             DateOnly today,
                                                             CancellationToken ct)
    {
        if (request.ApprovedLastWorkingDay == null ||
            today >= request.ApprovedLastWorkingDay ||
            request.Employee.Status != EmployeeStatus.Active ||
            request.EmployeeSeparation == null ||
            request.EmployeeSeparation.SettlementDone)
            throw new ApiException(409, "Withdrawal is only available before exit and settlement.");

        if (await db.PaySlips.AnyAsync(
                p => p.EmployeeSeparationId == request.EmployeeSeparationId && p.Status != PayslipStatus.Cancelled,
                ct))
        {
            throw new ApiException(
                409,
                "Cancel the existing settlement before requesting or approving withdrawal.");
        }
    }

    private static async Task CancelFutureRequestsAsync(AppDbContext db,
                                                        ICurrentUserService user,
                                                        TimeProvider clock,
                                                        ITimezoneService timezone,
                                                        IAttendanceTimesheetSyncService timesheetSync,
                                                        Guid employeeId,
                                                        DateOnly exit,
                                                        List<LeaveRequest> cancelledLeaves,
                                                        List<WfhRequest> cancelledWfh,
                                                        CancellationToken ct)
    {
        var leaves = await db.LeaveRequests.Where(r => r.EmployeeId == employeeId &&
                                                       r.EndDate > exit &&
                                                       (r.Status == RequestStatus.Pending ||
                                                        r.Status == RequestStatus.Approved)).ToListAsync(ct);
        var wfh = await db.WfhRequests.Include(r => r.Allocations).ThenInclude(a => a.Balance).Where(r
                              => r.EmployeeId == employeeId &&
                                 r.EndDate > exit &&
                                 (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved))
                          .ToListAsync(ct);

        if (leaves.Any(r => r.StartDate <= exit) || wfh.Any(r => r.StartDate <= exit))
        {
            throw new ApiException(
                409,
                "Cancel and resubmit leave/WFH spanning the agreed last working day before approval.");
        }

        foreach (var leave in leaves)
        {
            await LeaveExitCancellation.ApplyAsync(db, leave, clock.GetUtcNow().UtcDateTime, ct);
            cancelledLeaves.Add(leave);
        }

        foreach (var request in wfh)
        {
            // The validated resignation transition owns these employee-matched future requests.
            await WfhWorkflow.ApplyTerminalAsync(
                db,
                timezone,
                timesheetSync,
                clock,
                request.OrganizationId,
                request,
                WfhAction.Cancel,
                user.EmployeeId!.Value,
                null,
                ct);
            cancelledWfh.Add(request);
        }
    }

    public static Task PublishAsync(ResignationRequest request, ResignationEvent notification)
    {
        notification.OrganizationId = request.OrganizationId;
        notification.BranchId = request.BranchId;
        notification.EmployeeId = request.EmployeeId;
        notification.ResignationId = request.Id;
        notification.LastWorkingDay = request.ApprovedLastWorkingDay ?? request.RequestedLastWorkingDay;
        notification.Reason = request.WithdrawalRejectedReason ??
                              request.RejectedReason ?? request.WithdrawalReason ?? request.Reason;

        return notification switch
        {
            ResignationSubmittedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationApprovedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationRejectedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationWithdrawnEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationWithdrawalRequestedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationWithdrawalApprovedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationWithdrawalRejectedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(notification))
        };
    }
}

public static class LeaveExitCancellation
{
    public static async Task ApplyAsync(AppDbContext db, LeaveRequest request, DateTime now, CancellationToken ct)
    {
        if (request.Status == RequestStatus.Approved && request.Type != LeaveType.Unpaid)
        {
            var balance = await db.LeaveBalances.SingleOrDefaultAsync(
                              b => b.EmployeeId == request.EmployeeId && b.LeaveType == request.Type,
                              ct);

            if (balance == null)
            {
                balance = new()
                {
                    OrganizationId = request.OrganizationId, EmployeeId = request.EmployeeId, LeaveType = request.Type
                };
                db.LeaveBalances.Add(balance);
            }
            var statutory = await StatutoryLeaveAllocations.ReverseAsync(db, request, balance, ct);
            balance.Balance += request.TotalDays;
            var transaction = new LeaveTransaction
            {
                OrganizationId = request.OrganizationId, EmployeeId = request.EmployeeId, LeaveType = request.Type,
                Type = LeaveTransactionType.Reversal, Change = request.TotalDays, ReferenceId = request.Id,
                OrganizationEarnedChange = request.Type == LeaveType.Earned ? request.TotalDays - statutory : null,
                Note = "Approved future leave cancelled"
            };
            db.LeaveTransactions.Add(transaction);
        }
        request.Status = RequestStatus.Cancelled;
        request.CancelledAt = now;
    }
}

internal sealed class ResignationTransitionInput
{
    public string? Reason { get; set; }
    public DateOnly? ApprovedLastWorkingDay { get; set; }
    public bool WaiveNoticeShortfall { get; set; }
}