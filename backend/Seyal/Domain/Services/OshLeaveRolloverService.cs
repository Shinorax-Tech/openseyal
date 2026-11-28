using Seyal.Data;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public sealed class OshLeaveRolloverService(AppDbContext db, IEmployeeAssignmentService assignments)
{
    private const decimal OrdinaryCarryLimit = 30m;

    public async Task ReconcileBranchAsync(Guid branchId, DateOnly through, CancellationToken ct = default)
    {
        var organizationId = db.CurrentOrganizationId!.Value;
        var yearStart = new DateOnly(through.Year, 1, 1);
        var employeeIds = await db.StatutoryLeaveLots
                                  .Where(l => !l.ProtectedRefusal &&
                                              l.SharedTamilNaduPeriodStart == null &&
                                              l.PeriodStart < yearStart &&
                                              (l.SourceRegime ?? l.Coverage.Regime) == EarnedLeaveRegime.OshCode &&
                                              l.RemainingDays > 0m &&
                                              (l.Employee.ExitDate == null || l.Employee.ExitDate >= yearStart) &&
                                              l.Employee.Assignments.Any(a => a.BranchId == branchId &&
                                                                              a.CancelledAt == null &&
                                                                              a.EffectiveFrom <= through &&
                                                                              (a.EffectiveTo == null ||
                                                                               a.EffectiveTo > through)))
                                  .GroupBy(l => l.EmployeeId)
                                  .Where(g => g.Sum(l => l.RemainingDays) > OrdinaryCarryLimit)
                                  .Select(g => g.Key).OrderBy(id => id).ToListAsync(ct);

        foreach (var employeeId in employeeIds)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await assignments.LockAsync(organizationId, employeeId, ct);

            if ((await assignments.ResolveAsync(organizationId, employeeId, through, ct))?.BranchId != branchId)
                continue;

            var ordinary = await db.StatutoryLeaveLots
                                   .Where(l => l.EmployeeId == employeeId &&
                                               !l.ProtectedRefusal &&
                                               l.SharedTamilNaduPeriodStart == null &&
                                               l.PeriodStart < yearStart &&
                                               l.RemainingDays > 0m &&
                                               (l.SourceRegime ?? l.Coverage.Regime) == EarnedLeaveRegime.OshCode)
                                   .OrderBy(l => l.AvailableFrom).ThenBy(l => l.Id).ToListAsync(ct);
            var balance = await db.LeaveBalances.SingleOrDefaultAsync(
                              b => b.EmployeeId == employeeId && b.LeaveType == LeaveType.Earned,
                              ct);

            if (balance == null || ordinary.Sum(l => l.RemainingDays) <= OrdinaryCarryLimit)
                continue;

            var lotIds = ordinary.Select(l => l.Id).ToArray();
            var reservations = await db.StatutoryLeaveAllocations
                                       .Where(a => lotIds.Contains(a.LotId) &&
                                                   a.State == StatutoryLeaveAllocationState.Reserved)
                                       .OrderBy(a => a.Date).ThenBy(a => a.Id).ToListAsync(ct);
            var capacity = OrdinaryCarryLimit;

            foreach (var reservation in reservations)
            {
                var eligible = reservation.Days - reservation.PayableOnReleaseDays;
                var retained = Math.Min(eligible, capacity);
                capacity -= retained;
                reservation.PayableOnReleaseDays += eligible - retained;
            }

            foreach (var lot in ordinary)
            {
                var free = lot.RemainingDays - lot.ReservedDays;
                var retained = Math.Min(free, capacity);
                capacity -= retained;
                var excess = free - retained;
                if (excess > 0m)
                    StatutoryLeaveAllocations.MoveToPayable(db, lot, balance, excess, date: through);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }
}