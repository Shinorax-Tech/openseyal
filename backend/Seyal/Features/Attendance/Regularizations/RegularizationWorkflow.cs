using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Regularizations;

internal static class RegularizationWorkflow
{
    // The caller owns the transaction.
    public static async Task<AttendanceRegularizationRequest> CancelAsync(AppDbContext db,
                                                                          ICurrentUserService user,
                                                                          ITimezoneService timezone,
                                                                          TimeProvider clock,
                                                                          IAttendanceTimesheetSyncService
                                                                              timesheetSync,
                                                                          Guid id,
                                                                          string token,
                                                                          CancellationToken ct)
    {
        var query = db.AttendanceRegularizationRequests.AuthorizeScope(user, "", true)
                      .Where(r => r.EmployeeId == user.EmployeeId);
        var employeeId = await query.Where(r => r.Id == id).Select(r => (Guid?)r.EmployeeId).SingleOrDefaultAsync(ct) ??
                         throw new ApiException(404, "Regularization request not found.");
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {user.OrganizationId!.Value} AND \"Id\" = {employeeId} FOR UPDATE",
            ct);
        var request =
            await query.Include(r => r.Employee).ThenInclude(e => e.User).SingleOrDefaultAsync(r => r.Id == id, ct) ??
            throw new ApiException(404, "Regularization request not found.");

        if (!ConcurrencyTokenHelper.TryParseHeader(token, out var xmin))
            throw new ApiException(400, "Invalid If-Match token.");
        if (request.xmin != xmin)
            throw new ApiException(412, "The request changed concurrently.");
        if (request.Status != RequestStatus.Pending)
            throw new ApiException(409, "Only pending requests can be reviewed or cancelled.");

        db.Entry(request).Property(r => r.xmin).OriginalValue = xmin;
        var now = clock.GetUtcNow().UtcDateTime;

        request.Status = RequestStatus.Cancelled;
        request.CancelledAt = now;
        new AuditLoggerService(db, user).LogAction<AttendanceRegularizationRequest>(
            request.Id,
            AuditActionType.Custom,
            "Attendance regularization cancelled.",
            new
            {
                request.EmployeeId,
                request.Date,
                request.SessionId,
                request.ResultingSessionId,
                request.CheckIn,
                request.CheckOut,
                request.Timezone,
                request.Reason,
                request.Status,
                request.ApprovedById,
                request.ApprovedAt,
                request.RejectedById,
                request.RejectedAt,
                request.RejectedReason,
                request.CancelledAt
            });
        await db.SaveChangesAsync(ct);

        return request;
    }

    internal static async Task ApproveAsync(AppDbContext db,
                                            AttendanceRegularizationRequest request,
                                            ITimezoneService timezone,
                                            TimeProvider clock,
                                            IAttendanceTimesheetSyncService timesheetSync,
                                            CancellationToken ct)
    {
        await RegularizationRules.CheckPolicyAsync(db, request.BranchId, ct);
        var assignment =
            await new EmployeeAssignmentService(db, clock).ResolveAsync(
                request.OrganizationId,
                request.EmployeeId,
                request.Date,
                ct) ??
            throw new ApiException(409, "The dated employee assignment is unavailable.");

        if (assignment.BranchId != request.BranchId)
            throw new ApiException(409, "The dated assignment no longer matches request ownership.");

        AttendanceSession session;

        if (request.SessionId.HasValue)
        {
            session = await db.AttendanceSessions.SingleOrDefaultAsync(
                          s => s.Id == request.SessionId && s.EmployeeId == request.EmployeeId,
                          ct) ??
                      throw new ApiException(409, "The target session is no longer available.");

            if (session.xmin != request.OriginalSessionConcurrencyToken ||
                session.Date != request.Date ||
                session.BranchId != request.BranchId)
            {
                throw new ApiException(
                    409,
                    "The target session changed after submission. Submit a new request.");
            }
        }
        else
        {
            session = new()
            {
                OrganizationId = request.OrganizationId, EmployeeId = request.EmployeeId, Date = request.Date,
                BranchId = request.BranchId
            };
            db.AttendanceSessions.Add(session);
        }
        await RegularizationRules.CheckOverlapAsync(
            db,
            request.EmployeeId,
            request.SessionId,
            request.CheckIn,
            request.CheckOut,
            request.Id,
            false,
            ct);
        session.CheckIn = request.CheckIn;
        session.CheckOut = request.CheckOut;
        session.TotalMinutes = request.CheckOut.HasValue
                                   ? (int)(request.CheckOut.Value - request.CheckIn).TotalMinutes
                                   : null;
        request.ResultingSessionId = session.Id;
        if (!request.SessionId.HasValue)
            session.Timezone = request.Timezone;
        await timesheetSync.RecalculateDailyTimesheetAsync(
            request.OrganizationId,
            request.EmployeeId,
            request.Date,
            ct);

        // AppDbContext records request, session, and timesheet deltas with actor and branch in this transaction.
    }

    public static Task PublishAsync(AttendanceRegularizationRequest r)
    {
        RegularizationEvent? ev = r.Status switch
        {
            RequestStatus.Pending => new RegularizationRequestedEvent(),
            RequestStatus.Approved => new RegularizationApprovedEvent(),
            RequestStatus.Rejected => new RegularizationRejectedEvent(),
            _ => null
        };

        if (ev is null)
            return Task.CompletedTask;

        ev.OrganizationId = r.OrganizationId;
        ev.BranchId = r.BranchId;
        ev.EmployeeId = r.EmployeeId;
        ev.RequestId = r.Id;
        ev.Date = r.Date;
        ev.CheckIn = r.CheckIn;
        ev.CheckOut = r.CheckOut;
        ev.Timezone = r.Timezone;
        ev.Reason = r.Reason;
        ev.RejectedReason = r.RejectedReason;

        return ev switch
        {
            RegularizationRequestedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            RegularizationApprovedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            RegularizationRejectedEvent e => e.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            _ => Task.CompletedTask
        };
    }
}