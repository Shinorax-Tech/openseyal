using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;

namespace Seyal.Data;

internal static class ApprovalLifecyclePreparation
{
    public static async Task PrepareAsync(AppDbContext db, CancellationToken ct)
    {
        foreach (var entry in db.ChangeTracker.Entries().Where(e => e.Entity is IApprovalRequest &&
                                                                    e.State is EntityState.Modified or
                                                                               EntityState.Deleted).ToArray())
        {
            var request = (IApprovalRequest)entry.Entity;
            var cancelled = entry.State == EntityState.Deleted ||
                            request switch
                            {
                                LeaveRequest r => r.Status == RequestStatus.Cancelled,
                                WfhRequest r => r.Status == RequestStatus.Cancelled,
                                AttendanceRegularizationRequest r => r.Status == RequestStatus.Cancelled,
                                ReimbursementClaim r => r.DeletedAt != null,
                                ResignationRequest r => r.Status == ResignationStatus.Withdrawn,
                                _ => false
                            };

            if (!cancelled)
                continue;

            if (request is ReimbursementClaim claim)
                await ReimbursementReservations.ReleaseAsync(db, claim, ct);
            var rounds = await db.ApprovalRounds.Include(r => r.Steps)
                                 .Where(r => r.TargetRequestId == request.Id &&
                                             r.RequestType == ApprovalExecutionEngine.TypeOf(request) &&
                                             r.Status == ApprovalRoundStatus.Pending)
                                 .ToListAsync(ct);

            foreach (var round in rounds)
            {
                ApprovalExecutionEngine.Cancel(round);
                round.CompletedAt = db.Clock.GetUtcNow().UtcDateTime;
                foreach (var step in round.Steps.Where(s => s.Status == ApprovalStepStatus.Cancelled))
                    step.DecisionAt ??= round.CompletedAt;
            }

            if (request is LeaveRequest leave &&
                leave.Type != LeaveType.Unpaid &&
                (RequestStatus)entry.Property("Status").OriginalValue! == RequestStatus.Pending &&
                rounds.Count > 0)
            {
                var balance = await db.LeaveBalances.SingleAsync(
                                  b => b.EmployeeId == leave.EmployeeId && b.LeaveType == leave.Type,
                                  ct);

                if (balance.PendingDays < leave.TotalDays)
                    throw new ApiException(409, "The leave reservation is unavailable.");

                await StatutoryLeaveAllocations.ResolveAsync(db, leave, balance, false, ct);
                balance.PendingDays -= leave.TotalDays;
            }
        }
    }
}