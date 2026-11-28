using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public sealed class OrganizationLeaveEncashment(AppDbContext db,
                                                IEmployeeAssignmentService assignments,
                                                EarnedLeaveCoverageResolver coverage,
                                                EarnedLeaveBenefitScheduleResolver benefits)
{
    // Caller owns the payroll transaction and the employee lock.
    public async Task<OrganizationLeaveEncashmentSnapshot?> ReserveAsync(Employee employee, CancellationToken ct)
    {
        if (employee.ExitDate is not { } exitDate)
            return null;

        var assignment = await assignments.ResolveAsync(employee.OrganizationId, employee.Id, exitDate, ct);

        if (assignment == null)
            return null;

        var scope = await coverage.ResolveEmployeeAsync(assignment, exitDate, ct);

        if (scope?.Regime != EarnedLeaveRegime.OrganizationOnly)
            return null;

        var schedule = await benefits.ResolveAsync(employee.OrganizationId, assignment.BranchId, exitDate, ct);

        if (schedule == null)
            return null;

        if (await db.OrganizationLeaveEncashmentSnapshots.AnyAsync(
                s => s.EmployeeId == employee.Id &&
                     s.ExitDate == exitDate &&
                     s.State != OrganizationLeaveEncashmentState.Released,
                ct))
            throw new ApiException(409, "An active organization leave encashment already exists for this exit.");

        var days = 0m;

        if (schedule.AllowOrganizationEncashment)
        {
            if (!await db.EarnedLeaveBenefitCheckpoints.AnyAsync(
                     c => c.EmployeeId == employee.Id && c.ProcessedThrough >= exitDate,
                     ct))
                throw new ApiException(409, "Earned leave must be reconciled through the employee's exit date.");

            var balance = await FindBalanceAsync(employee.Id, ct);

            if (balance == null &&
                await db.LeaveBalances.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                    b => b.EmployeeId == employee.Id && b.LeaveType == LeaveType.Earned,
                    ct))
                throw new ApiException(409, "Restore the archived earned-leave balance before calculating encashment.");

            if (balance != null)
            {
                var (statutoryDays, statutoryReserved) =
                    await StatutoryLeaveAllocations.ReadTotalsAsync(db, employee.Id, ct);

                if (balance.PendingDays > statutoryReserved)
                    throw new ApiException(409, "Resolve pending earned-leave reservations before encashment.");

                days = Math.Max(0m, balance.Balance - statutoryDays);
                balance.PendingDays += days;
            }
        }

        return new()
        {
            OrganizationId = employee.OrganizationId, EmployeeId = employee.Id, ExitDate = exitDate,
            BenefitScheduleId = schedule.Id, Days = days, State = OrganizationLeaveEncashmentState.Reserved
        };
    }

    public async Task ApplyRunTransitionAsync(IEnumerable<PaySlip> slips, bool finalize, CancellationToken ct)
    {
        var ids = slips.Select(s => s.Id).ToArray();
        var snapshots = await db.OrganizationLeaveEncashmentSnapshots.Where(s => ids.Contains(s.PaySlipId))
                                .OrderBy(s => s.EmployeeId).ToListAsync(ct);
        var statutory = await db.StatutoryLeaveCashouts.Include(c => c.Coverage)
                                .Include(c => c.Allocations).ThenInclude(a => a.Lot)
                                .Where(c => c.PaySlipId != null && ids.Contains(c.PaySlipId.Value))
                                .OrderBy(c => c.EmployeeId).ToListAsync(ct);
        var employeeIds = snapshots.Select(s => (s.OrganizationId, s.EmployeeId))
                                   .Concat(statutory.Select(s => (s.OrganizationId, s.EmployeeId)))
                                   .Distinct().OrderBy(pair => pair.EmployeeId);
        foreach (var (organizationId, employeeId) in employeeIds)
            await assignments.LockAsync(organizationId, employeeId, ct);

        foreach (var lot in statutory.SelectMany(s => s.Allocations).Select(a => a.Lot).DistinctBy(l => l.Id))
            await db.Entry(lot).ReloadAsync(ct);

        foreach (var cashout in statutory)
        {
            await db.Entry(cashout).ReloadAsync(ct);
            if (finalize && cashout.State == StatutoryLeaveCashoutState.Attached)
                await StatutoryLeaveCashoutAccounting.ValidateSeparationReservationAsync(db, cashout, ct);
            await StatutoryLeaveCashoutAccounting.ApplyAsync(db, cashout, finalize, ct);
        }

        foreach (var snapshot in snapshots)
        {
            await db.Entry(snapshot).ReloadAsync(ct);

            if (snapshot.State == OrganizationLeaveEncashmentState.Released ||
                (finalize && snapshot.State == OrganizationLeaveEncashmentState.Consumed))
                continue;

            if (snapshot.Days > 0m)
            {
                var balance = await FindBalanceAsync(snapshot.EmployeeId, ct) ??
                              throw new ApiException(409, "The reserved earned-leave balance is unavailable.");

                if (snapshot.State == OrganizationLeaveEncashmentState.Reserved)
                {
                    if (balance.PendingDays < snapshot.Days)
                        throw new ApiException(409, "The earned-leave encashment reservation is unavailable.");

                    balance.PendingDays -= snapshot.Days;
                }

                if (finalize)
                {
                    if (balance.Balance < snapshot.Days)
                        throw new ApiException(409, "There are insufficient earned-leave days for encashment.");

                    Append(balance, snapshot, -snapshot.Days);
                }
                else if (snapshot.State == OrganizationLeaveEncashmentState.Consumed)
                    Append(balance, snapshot, snapshot.Days);
            }

            snapshot.State = finalize
                                 ? OrganizationLeaveEncashmentState.Consumed
                                 : OrganizationLeaveEncashmentState.Released;
        }
    }

    private Task<LeaveBalance?> FindBalanceAsync(Guid employeeId, CancellationToken ct)
        => db.LeaveBalances.SingleOrDefaultAsync(
            b => b.EmployeeId == employeeId && b.LeaveType == LeaveType.Earned,
            ct);

    private void Append(LeaveBalance balance, OrganizationLeaveEncashmentSnapshot snapshot, decimal days)
    {
        balance.Balance += days;
        db.LeaveTransactions.Add(
            new()
            {
                OrganizationId = snapshot.OrganizationId, EmployeeId = snapshot.EmployeeId,
                LeaveType = LeaveType.Earned,
                AttributionDate = snapshot.ExitDate,
                Type = days < 0m ? LeaveTransactionType.Debit : LeaveTransactionType.Reversal, Change = days,
                OrganizationEarnedChange = days,
                Note = days < 0m
                           ? $"Organization leave encashment finalized ({snapshot.PaySlipId})"
                           : $"Organization leave encashment reversed ({snapshot.PaySlipId})"
            });
    }
}