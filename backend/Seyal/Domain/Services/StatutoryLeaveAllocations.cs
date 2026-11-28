using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public static class StatutoryLeaveAllocations
{
    public static async Task<(decimal Remaining, decimal Reserved)> ReadTotalsAsync(AppDbContext db,
        Guid employeeId,
        CancellationToken ct)
    {
        var totals = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == employeeId)
                             .GroupBy(l => l.EmployeeId)
                             .Select(g => new
                                 { Remaining = g.Sum(l => l.RemainingDays), Reserved = g.Sum(l => l.ReservedDays) })
                             .SingleOrDefaultAsync(ct);

        return (totals?.Remaining ?? 0m, totals?.Reserved ?? 0m);
    }

    public static async Task ReserveAsync(AppDbContext db,
                                          LeaveRequest request,
                                          LeaveBalance balance,
                                          CancellationToken ct)
    {
        if (request.Type != LeaveType.Earned)
            return;

        var lots = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == request.EmployeeId && l.RemainingDays > 0)
                           .OrderBy(l => l.ProtectedRefusal).ThenBy(l => l.AvailableFrom).ThenBy(l => l.Id)
                           .ToListAsync(ct);

        if (lots.Count == 0)
            return;

        var untrackedAvailable = balance.Balance -
                                 lots.Sum(l => l.RemainingDays) -
                                 (balance.PendingDays - lots.Sum(l => l.ReservedDays));
        var dates = db.RequestDayAllocations.Local.Where(d => d.LeaveRequestId == request.Id && d.Days > 0m)
                      .Select(d => (d.Date, d.Days)).OrderBy(d => d.Date).ToArray();
        if (dates.Length == 0)
            dates = [(request.StartDate, request.TotalDays)];

        foreach (var (date, days) in dates)
        {
            var outstanding = days;

            foreach (var lot in lots.Where(l => l.AvailableFrom <= date && l.RemainingDays > l.ReservedDays))
            {
                var allocated = Math.Min(outstanding, lot.RemainingDays - lot.ReservedDays);
                lot.ReservedDays += allocated;
                db.StatutoryLeaveAllocations.Add(
                    new()
                    {
                        OrganizationId = request.OrganizationId, Lot = lot, Request = request, Date = date,
                        Days = allocated,
                        State = StatutoryLeaveAllocationState.Reserved
                    });

                outstanding -= allocated;

                if (outstanding == 0)
                    break;
            }

            untrackedAvailable -= outstanding;

            if (untrackedAvailable < 0m)
            {
                throw new ApiException(
                    409,
                    "There are insufficient earned-leave days available on the requested dates.");
            }
        }
    }

    public static async Task<decimal> ResolveAsync(AppDbContext db,
                                                   LeaveRequest request,
                                                   LeaveBalance balance,
                                                   bool approve,
                                                   CancellationToken ct)
    {
        if (request.Type != LeaveType.Earned)
            return 0m;

        var allocations = await LoadAsync(db, request.Id, ct);
        var statutory = 0m;

        foreach (var allocation in allocations.Where(a => a.State == StatutoryLeaveAllocationState.Reserved))
        {
            allocation.Lot.ReservedDays -= allocation.Days;

            if (approve)
            {
                allocation.Lot.RemainingDays -= allocation.Days;
                statutory += allocation.Days;
            }
            else if (allocation.PayableOnReleaseDays > 0m)
                MoveToPayable(db, allocation.Lot, balance, allocation.PayableOnReleaseDays, request.Id);

            allocation.State =
                approve ? StatutoryLeaveAllocationState.Consumed : StatutoryLeaveAllocationState.Released;
        }

        return statutory;
    }

    public static async Task<decimal> ReverseAsync(AppDbContext db,
                                                   LeaveRequest request,
                                                   LeaveBalance balance,
                                                   CancellationToken ct)
    {
        if (request.Type != LeaveType.Earned)
            return 0m;

        var allocations = await LoadAsync(db, request.Id, ct);
        var statutory = 0m;

        foreach (var allocation in allocations.Where(a => a.State == StatutoryLeaveAllocationState.Consumed))
        {
            allocation.Lot.RemainingDays += allocation.Days;
            statutory += allocation.Days;
            if (allocation.PayableOnReleaseDays > 0m)
                MoveToPayable(db, allocation.Lot, balance, allocation.PayableOnReleaseDays, request.Id);
            allocation.State = StatutoryLeaveAllocationState.Reversed;
        }

        return statutory;
    }

    internal static void MoveToPayable(AppDbContext db,
                                       StatutoryLeaveLot lot,
                                       LeaveBalance balance,
                                       decimal days,
                                       Guid? requestId = null,
                                       DateOnly? date = null)
    {
        lot.RemainingDays -= days;
        lot.PayableDays += days;
        balance.Balance -= days;
        db.LeaveTransactions.Add(
            new()
            {
                OrganizationId = lot.OrganizationId, EmployeeId = lot.EmployeeId, LeaveType = LeaveType.Earned,
                Type = LeaveTransactionType.Debit, Change = -days, AttributionDate = date, ReferenceId = requestId,
                OrganizationEarnedChange = 0m,
                Note = $"OSH year-end excess marked payable ({lot.Id})"
            });
    }

    private static async Task<IEnumerable<StatutoryLeaveAllocation>> LoadAsync(AppDbContext db,
                                                                               Guid requestId,
                                                                               CancellationToken ct)
    {
        var persisted = await db.StatutoryLeaveAllocations.Include(a => a.Lot)
                                .Where(a => a.RequestId == requestId).ToListAsync(ct);

        return db.StatutoryLeaveAllocations.Local.Where(a => a.RequestId == requestId)
                 .Concat(persisted).DistinctBy(a => a.Id);
    }
}