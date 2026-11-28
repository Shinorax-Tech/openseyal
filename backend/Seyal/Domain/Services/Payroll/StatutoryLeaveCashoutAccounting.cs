using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Payroll;

public static class StatutoryLeaveCashoutAccounting
{
    public static async Task ValidateSeparationReservationAsync(AppDbContext db,
                                                                StatutoryLeaveCashout quote,
                                                                CancellationToken ct)
    {
        var regime = quote.SourceRegime ?? quote.Coverage.Regime;

        if (quote.Kind != StatutoryLeaveCashoutKind.Separation || regime != EarnedLeaveRegime.OshCode)
            return;

        var unquoted = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == quote.EmployeeId &&
                                                              (l.SourceRegime ?? l.Coverage.Regime) == regime &&
                                                              l.AvailableFrom <= quote.AsOf)
                               .AnyAsync(
                                   l => l.RemainingDays !=
                                        db.StatutoryLeaveCashoutAllocations
                                          .Where(a => a.CashoutId == quote.Id && a.LotId == l.Id)
                                          .Sum(a => a.UsableDays) ||
                                        l.PayableDays !=
                                        db.StatutoryLeaveCashoutAllocations
                                          .Where(a => a.CashoutId == quote.Id && a.LotId == l.Id)
                                          .Sum(a => a.ExcessPayableDays),
                                   ct);

        if (unquoted)
        {
            throw new ApiException(
                409,
                "The OSH separation cashout no longer covers the full balance. Release and reassess it.");
        }
    }

    public static async Task ReserveAsync(AppDbContext db,
                                          StatutoryLeaveCashout quote,
                                          decimal unpostedAvailable,
                                          CancellationToken ct)
    {
        var regime = quote.SourceRegime ?? quote.Coverage.Regime;
        var lots = await db.StatutoryLeaveLots
                           .Where(l => l.EmployeeId == quote.EmployeeId &&
                                       (l.SourceRegime ?? l.Coverage.Regime) == regime &&
                                       l.AvailableFrom <= quote.AsOf &&
                                       (l.RemainingDays > l.ReservedDays || l.PayableDays > l.PayableReservedDays))
                           .OrderBy(l => l.PeriodStart).ThenBy(l => l.ProtectedRefusal).ThenBy(l => l.Id)
                           .ToListAsync(ct);

        if (quote.Kind == StatutoryLeaveCashoutKind.Separation)
        {
            var unsettled = await db.StatutoryLeaveLots.AnyAsync(
                                l => l.EmployeeId == quote.EmployeeId &&
                                     (l.SourceRegime ?? l.Coverage.Regime) == regime &&
                                     (l.ReservedDays > 0m || l.PayableReservedDays > 0m),
                                ct);
            var required = unpostedAvailable + lots.Sum(l => l.RemainingDays + l.PayableDays);

            if (unsettled || quote.Days != required)
            {
                throw new ApiException(
                    409,
                    "Resolve pending statutory reservations and assess the full separation balance.");
            }
        }

        var outstanding = quote.Days;
        var usableReserved = 0m;

        foreach (var lot in lots)
        {
            var excess = Math.Min(outstanding, lot.PayableDays - lot.PayableReservedDays);
            var usable = quote.Kind == StatutoryLeaveCashoutKind.YearEndExcess
                             ? 0m
                             : Math.Min(outstanding - excess, lot.RemainingDays - lot.ReservedDays);

            if (excess + usable == 0m)
                continue;

            lot.PayableReservedDays += excess;
            lot.ReservedDays += usable;
            usableReserved += usable;
            quote.Allocations.Add(
                new()
                {
                    OrganizationId = quote.OrganizationId, Lot = lot, Cashout = quote,
                    UsableDays = usable, ExcessPayableDays = excess
                });
            outstanding -= excess + usable;

            if (outstanding == 0m)
                break;
        }

        if (outstanding > unpostedAvailable)
            throw new ApiException(409, "The assessment exceeds the available statutory days for this payment.");

        quote.UnpostedSeparationDays = outstanding;

        if (usableReserved > 0m)
        {
            var balance = await BalanceAsync(db, quote.EmployeeId, ct);
            balance.PendingDays += usableReserved;
        }
    }

    public static async Task ApplyAsync(AppDbContext db,
                                        StatutoryLeaveCashout quote,
                                        bool finalize,
                                        CancellationToken ct)
    {
        if (quote.State == StatutoryLeaveCashoutState.Released ||
            (finalize && quote.State == StatutoryLeaveCashoutState.Consumed))
            return;

        var reserved = quote.State is StatutoryLeaveCashoutState.Approved or StatutoryLeaveCashoutState.Attached;
        var usable = quote.Allocations.Sum(a => a.UsableDays);

        if (usable > 0m)
        {
            var balance = await BalanceAsync(db, quote.EmployeeId, ct);
            if (reserved)
                balance.PendingDays -= usable;

            var change = finalize ? -usable : reserved ? 0m : usable;

            if (change != 0m)
            {
                balance.Balance += change;
                db.LeaveTransactions.Add(
                    new()
                    {
                        OrganizationId = quote.OrganizationId, EmployeeId = quote.EmployeeId,
                        LeaveType = LeaveType.Earned,
                        AttributionDate = quote.AsOf,
                        Note = $"Statutory leave cashout {(finalize ? "finalized" : "reversed")} ({quote.Id})",
                        Type = finalize ? LeaveTransactionType.Debit : LeaveTransactionType.Reversal, Change = change,
                        OrganizationEarnedChange = 0m
                    });
            }
        }

        foreach (var allocation in quote.Allocations)
        {
            if (reserved)
            {
                allocation.Lot.ReservedDays -= allocation.UsableDays;
                allocation.Lot.PayableReservedDays -= allocation.ExcessPayableDays;
            }

            if (finalize || !reserved)
            {
                var direction = finalize ? -1 : 1;
                allocation.Lot.RemainingDays += direction * allocation.UsableDays;
                allocation.Lot.PayableDays += direction * allocation.ExcessPayableDays;
            }
        }
        quote.State = finalize ? StatutoryLeaveCashoutState.Consumed : StatutoryLeaveCashoutState.Released;
    }

    private static async Task<LeaveBalance> BalanceAsync(AppDbContext db, Guid employeeId, CancellationToken ct)
        => await db.LeaveBalances.SingleOrDefaultAsync(
               b => b.EmployeeId == employeeId && b.LeaveType == LeaveType.Earned,
               ct) ??
           throw new ApiException(409, "An active earned-leave balance is required.");
}