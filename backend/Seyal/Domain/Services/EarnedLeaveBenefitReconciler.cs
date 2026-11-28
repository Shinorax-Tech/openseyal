using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public sealed class EarnedLeaveBenefitReconciler(AppDbContext db, IEmployeeAssignmentService assignments)
{
    public async Task ReconcileBranchAsync(Guid branchId, DateOnly through, CancellationToken ct = default)
    {
        var organizationId = db.CurrentOrganizationId!.Value;
        var schedules = await db.EarnedLeaveBenefitSchedules.AsNoTracking()
                                .Where(s => s.EffectiveFrom <= through)
                                .OrderByDescending(s => s.EffectiveFrom)
                                .ToListAsync(ct);

        if (schedules.Count == 0 || schedules.All(s => s.InheritOrganization))
            return;

        var start = schedules.Last(s => !s.InheritOrganization).EffectiveFrom;
        var employeeIds = await (from assignment in db.EmployeeAssignments
                                 let employee = assignment.Employee
                                 let cutoff = employee.ExitDate < through ? employee.ExitDate!.Value : through
                                 where assignment.BranchId == branchId &&
                                       assignment.CancelledAt == null &&
                                       employee.Status != EmployeeStatus.Inactive &&
                                       employee.JoinedAt <= cutoff &&
                                       cutoff >= start &&
                                       assignment.EffectiveFrom <= cutoff &&
                                       (assignment.EffectiveTo == null || assignment.EffectiveTo > cutoff) &&
                                       !db.EarnedLeaveBenefitCheckpoints.Any(c
                                           => c.EmployeeId == employee.Id && c.ProcessedThrough >= cutoff)
                                 select employee.Id).Distinct().OrderBy(id => id).ToListAsync(ct);

        foreach (var employeeId in employeeIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await assignments.LockAsync(organizationId, employeeId, ct);

            var employee = await db.Employees.AsNoTracking()
                                   .Where(e => e.Id == employeeId &&
                                               e.Status != EmployeeStatus.Inactive)
                                   .Include(e => e.Assignments.Where(a
                                       => a.CancelledAt == null &&
                                          a.EffectiveFrom <= through))
                                   .SingleOrDefaultAsync(ct);

            if (employee == null)
                continue;

            var cutoff = employee.ExitDate < through ? employee.ExitDate!.Value : through;

            if (FindAssignment(employee.Assignments, cutoff)?.BranchId != branchId)
                continue;

            var checkpoint = await db.EarnedLeaveBenefitCheckpoints.SingleOrDefaultAsync(
                                 c => c.EmployeeId == employeeId,
                                 ct);

            if (checkpoint?.ProcessedThrough >= cutoff)
                continue;

            var employeeBranches = employee.Assignments.Select(a => a.BranchId).ToHashSet();
            var applicable = schedules.Where(s => s.BranchId == null || employeeBranches.Contains(s.BranchId.Value))
                                      .ToArray();
            var earliest = applicable.LastOrDefault(s => !s.InheritOrganization)?.EffectiveFrom;

            if (earliest == null)
                continue;

            var from = checkpoint == null
                           ? employee.JoinedAt > earliest.Value ? employee.JoinedAt : earliest.Value
                           : checkpoint.ProcessedThrough.AddDays(1);

            if (from > cutoff)
                continue;

            var balance = await db.LeaveBalances.SingleOrDefaultAsync(
                              b => b.EmployeeId == employeeId && b.LeaveType == LeaveType.Earned,
                              ct);

            if (balance == null &&
                await db.LeaveBalances.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(
                    b => b.EmployeeId == employeeId && b.LeaveType == LeaveType.Earned,
                    ct))
            {
                // An archived balance requires a reviewed restore before new organization benefits can post.
                continue;
            }

            var (statutoryDays, statutoryReserved) = await StatutoryLeaveAllocations.ReadTotalsAsync(
                                                         db,
                                                         employeeId,
                                                         ct);
            var replay = balance != null && from < cutoff
                             ? await ReadReplayHistoryAsync(organizationId, employeeId, from, ct)
                             : null;

            for (var date = from; date <= cutoff; date = date.AddDays(1))
            {
                var historical = FindAssignment(employee.Assignments, date);

                if (historical == null)
                    continue;

                var schedule = ResolveSchedule(applicable, historical.BranchId, date);

                if (schedule == null)
                    continue;

                var joining = date == employee.JoinedAt ? schedule.JoiningGrantDays : 0m;
                var credit = CalculateCredit(schedule, employee.JoinedAt, date);
                var rollover = date.Day == 1 && date.Month == schedule.LeaveYearStartMonth;
                var organizationPending = Math.Max(0m, (balance?.PendingDays ?? 0m) - statutoryReserved);
                var organizationBalance = Math.Max(0m, (balance?.Balance ?? 0m) - statutoryDays);
                var historicalBalance = replay == null
                                            ? organizationBalance
                                            : Math.Max(
                                                0m,
                                                organizationBalance -
                                                replay.Movements.Where(m => m.Date >= date).Sum(m => m.Days));

                if (balance != null && rollover)
                {
                    var historicallyPending = replay?.Pending.Where(p => p.From < date &&
                                                                         (p.Resolved == null || p.Resolved >= date))
                                                    .Sum(p => p.Days) ??
                                              organizationPending;
                    var excess = Math.Max(
                        0m,
                        historicalBalance - Math.Max(historicallyPending, schedule.CarryForwardDays));
                    var lapse = Math.Min(excess, Math.Max(0m, organizationBalance - organizationPending));

                    if (lapse > 0m)
                    {
                        Append(balance, date, -lapse, "Organization earned leave rollover", schedule.Id);
                        historicalBalance -= lapse;
                    }
                }

                if (joining <= 0m && credit <= 0m)
                    continue;

                if (balance == null)
                {
                    balance = new()
                    {
                        OrganizationId = organizationId, EmployeeId = employeeId, LeaveType = LeaveType.Earned
                    };
                    db.LeaveBalances.Add(balance);
                }

                var joinedCredit = Credit(
                    balance,
                    schedule,
                    date,
                    joining,
                    "Organization earned leave joining grant",
                    historicalBalance);
                Credit(
                    balance,
                    schedule,
                    date,
                    credit,
                    "Organization earned leave period credit",
                    historicalBalance + joinedCredit);
            }

            if (checkpoint == null)
            {
                checkpoint = new() { OrganizationId = organizationId, EmployeeId = employeeId };
                db.EarnedLeaveBenefitCheckpoints.Add(checkpoint);
            }
            checkpoint.ProcessedThrough = cutoff;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    private static EmployeeAssignment? FindAssignment(IEnumerable<EmployeeAssignment> history, DateOnly date)
        => history.SingleOrDefault(a => a.EffectiveFrom <= date && (a.EffectiveTo == null || a.EffectiveTo > date));

    private static EarnedLeaveBenefitSchedule? ResolveSchedule(IEnumerable<EarnedLeaveBenefitSchedule> schedules,
                                                               Guid branchId,
                                                               DateOnly date)
    {
        var branch = schedules.FirstOrDefault(s => s.BranchId == branchId && s.EffectiveFrom <= date);

        return branch is { InheritOrganization: false }
                   ? branch
                   : schedules.FirstOrDefault(s => s.BranchId == null && s.EffectiveFrom <= date);
    }

    internal static decimal CalculateCredit(EarnedLeaveBenefitSchedule schedule, DateOnly joinedAt, DateOnly date)
    {
        var eligibility = joinedAt.AddDays(schedule.EligibilityAfterDays);

        if (date < eligibility)
            return 0m;

        var months = schedule.CreditFrequency switch
        {
            AccrualFrequency.Monthly => 1,
            AccrualFrequency.Quarterly => 3,
            AccrualFrequency.HalfYearly => 6,
            AccrualFrequency.Yearly => 12,
            _ => throw new ArgumentOutOfRangeException(nameof(schedule.CreditFrequency))
        };
        var anchor = schedule.CreditFrequency == AccrualFrequency.Yearly ? schedule.LeaveYearStartMonth : 1;
        var elapsed = (date.Month - anchor + 12) % months;
        var start = new DateOnly(date.Year, date.Month, 1).AddMonths(-elapsed);

        if (start == date)
            return schedule.CreditDays;

        if (schedule.FirstCredit != EarnedLeaveFirstCredit.ProratedFirstPeriod || date != eligibility)
            return 0m;

        var next = start.AddMonths(months);

        return Math.Round(
            schedule.CreditDays *
            (next.DayNumber - date.DayNumber) /
            (next.DayNumber - start.DayNumber),
            2,
            MidpointRounding.AwayFromZero);
    }

    private async Task<ReplayHistory> ReadReplayHistoryAsync(Guid organizationId,
                                                             Guid employeeId,
                                                             DateOnly from,
                                                             CancellationToken ct)
    {
        var organizationTimeZone =
            await db.Organizations.Where(c => c.Id == organizationId).Select(c => c.Timezone).SingleAsync(ct);
        var timezone = TimeZoneInfo.FindSystemTimeZoneById(organizationTimeZone);

        DateOnly LocalDate(DateTime utc)
            => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, timezone));

        var earliestUtc = from.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var movements = await db.LeaveTransactions.AsNoTracking()
                                .Where(t => t.EmployeeId == employeeId &&
                                            t.LeaveType == LeaveType.Earned &&
                                            (t.AttributionDate >= from ||
                                             (t.AttributionDate == null &&
                                              t.CreatedAt >= earliestUtc)))
                                .Select(t => new
                                {
                                    t.AttributionDate, t.CreatedAt,
                                    Days = t.OrganizationEarnedChange ?? t.Change
                                })
                                .ToListAsync(ct);
        var requests = await db.LeaveRequests.AsNoTracking().Where(r
                                   => r.EmployeeId == employeeId &&
                                      r.Type == LeaveType.Earned &&
                                      (r.Status == RequestStatus.Pending ||
                                       r.ApprovedAt >= earliestUtc ||
                                       r.RejectedAt >= earliestUtc ||
                                       r.CancelledAt >= earliestUtc))
                               .Select(r => new
                               {
                                   r.CreatedAt, r.ApprovedAt, r.RejectedAt,
                                   r.CancelledAt,
                                   OrganizationDays = r.TotalDays -
                                                      db.StatutoryLeaveAllocations
                                                        .Where(a => a.RequestId == r.Id)
                                                        .Sum(a => a.Days)
                               }).ToListAsync(ct);

        return new(
            movements.Select(m => (m.AttributionDate ?? LocalDate(m.CreatedAt), m.Days)).ToArray(),
            requests.Select(r =>
            {
                var resolved = r.ApprovedAt ?? r.RejectedAt ?? r.CancelledAt;

                return (LocalDate(r.CreatedAt), resolved.HasValue ? (DateOnly?)LocalDate(resolved.Value) : null,
                        Math.Max(0m, r.OrganizationDays));
            }).ToArray());
    }

    private decimal Credit(LeaveBalance balance,
                           EarnedLeaveBenefitSchedule schedule,
                           DateOnly date,
                           decimal days,
                           string note,
                           decimal dueDateBalance)
    {
        var amount = Math.Min(days, Math.Max(0m, schedule.MaxBalanceDays - dueDateBalance));
        if (amount > 0m)
            Append(balance, date, amount, note, schedule.Id);

        return amount;
    }

    private void Append(LeaveBalance balance, DateOnly date, decimal amount, string note, Guid scheduleId)
    {
        balance.Balance += amount;
        db.LeaveTransactions.Add(
            new()
            {
                OrganizationId = balance.OrganizationId, EmployeeId = balance.EmployeeId, LeaveType = LeaveType.Earned,
                Type = amount > 0m ? LeaveTransactionType.Credit : LeaveTransactionType.Debit,
                OrganizationEarnedChange = amount, Change = amount, Note = $"{note} ({scheduleId})",
                AttributionDate = date
            });
    }

    private sealed record ReplayHistory((DateOnly Date, decimal Days)[] Movements,
                                        (DateOnly From, DateOnly? Resolved, decimal Days)[] Pending);
}