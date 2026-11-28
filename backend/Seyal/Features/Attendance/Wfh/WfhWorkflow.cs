using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public static class WfhWorkflow
{
    public static async Task<(WfhRequest? Request, int Status, string? Error)> TransitionAsync(AppDbContext db,
        ITimezoneService timezone,
        IAttendanceTimesheetSyncService timesheetSync,
        TimeProvider clock,
        Guid organizationId,
        Guid requestId,
        string ifMatch,
        WfhAction action,
        Guid actorId,
        ICurrentUserService user,
        string? reason,
        CancellationToken ct,
        bool saveChanges = true)
    {
        if (!Enum.IsDefined(action))
            return (null, 400, "Unknown WFH action.");

        if (action != WfhAction.Cancel)
            return (null, 400, "Only cancellation is supported by this transition.");

        var requestQuery = db.WfhRequests.AuthorizeScope(user, "", true);
        var request = await requestQuery.Include(r => r.Employee).ThenInclude(e => e.ProfileImage)
                                        .Include(r => r.Employee).ThenInclude(e => e.User)
                                        .Include(r => r.Employee).ThenInclude(e => e.Branch)
                                        .Include(r => r.Employee).ThenInclude(e => e.Department)
                                        .Include(r => r.Allocations).ThenInclude(a => a.Balance)
                                        .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (request == null)
            return (null, 404, "Request not found.");

        if (request.EmployeeId != actorId)
            return (null, 403, "Forbidden.");
        if (!ConcurrencyTokenHelper.TryParseHeader(ifMatch, out var xmin))
            return (null, 400, "Invalid If-Match token.");
        if (request.Status is not (RequestStatus.Pending or RequestStatus.Approved))
            return (null, 409, "Request cannot be cancelled.");

        var today = await WfhRules.TodayAsync(timezone, clock, organizationId, request.Employee.BranchId, ct);

        if (request.StartDate < today)
            return (null, 409, "Request has already started.");
        if (request.StartDate == today &&
            await db.AttendanceSessions.AnyAsync(s => s.EmployeeId == request.EmployeeId && s.Date == today, ct))
            return (null, 409, "Cannot cancel after clock-in.");

        await ApplyTerminalAsync(
            db,
            timezone,
            timesheetSync,
            clock,
            organizationId,
            request,
            action,
            actorId,
            reason,
            ct);
        db.Entry(request).Property(r => r.xmin).OriginalValue = xmin;

        if (saveChanges)
        {
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // The request, allocations, balances, and timesheets all participate in one
                // transition. A failed SaveChanges must discard every tracked mutation before
                // another batch item is processed.
                db.ChangeTracker.Clear();

                return (null, 412, "Request or balance changed concurrently.");
            }
        }

        return (request, 200, null);
    }

    internal static async Task ApplyTerminalAsync(AppDbContext db,
                                                  ITimezoneService timezone,
                                                  IAttendanceTimesheetSyncService timesheetSync,
                                                  TimeProvider clock,
                                                  Guid organizationId,
                                                  WfhRequest request,
                                                  WfhAction action,
                                                  Guid actorId,
                                                  string? reason,
                                                  CancellationToken ct)
    {
        if (!Enum.IsDefined(action))
            throw new ApiException(400, "Unknown WFH action.");

        var priorStatus = request.Status;

        foreach (var group in request.Allocations.GroupBy(a => a.WfhBalanceId))
        {
            var balance = group.First().Balance;
            var days = group.Sum(a => a.Days);
            if (priorStatus == RequestStatus.Pending)
                balance.PendingDays -= days;
            if (priorStatus == RequestStatus.Approved)
                balance.UsedDays -= days;
            if (action == WfhAction.Approve)
                balance.UsedDays += days;
        }
        var now = clock.GetUtcNow().UtcDateTime;

        switch (action)
        {
            case WfhAction.Approve:
                request.Status = RequestStatus.Approved;
                request.ApprovedById = actorId;
                request.ApprovedAt = now;

                break;
            case WfhAction.Reject:
                request.Status = RequestStatus.Rejected;
                request.RejectedById = actorId;
                request.RejectedAt = now;
                request.RejectedReason = reason;

                break;
            case WfhAction.Cancel:
                request.Status = RequestStatus.Cancelled;
                request.CancelledAt = now;

                break;
            default:
                throw new ApiException(400, "Unknown action.");
        }

        if (action is WfhAction.Approve or WfhAction.Cancel)
            await WfhTimesheetSync.RecalculateAsync(db, timesheetSync, timezone, clock, request, ct);
    }
}