using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public interface ILeavePolicySyncService
{
    Task AllocateOnboardingLeavesAsync(Employee employee, CancellationToken ct = default);

    Task PropagatePolicyDiffAsync(LeavePolicy policy,
                                  decimal oldAllowance,
                                  decimal newAllowance,
                                  CancellationToken ct = default);

    Task ClampBalancesForBranchTransferAsync(Employee employee,
                                             Guid oldBranchId,
                                             Guid newBranchId,
                                             CancellationToken ct = default);

    Task ApplyScheduledTransfersAsync(Guid branchId, CancellationToken ct = default);
    Task AccrueAsync(Guid branchId, DateOnly localDate, CancellationToken ct = default);
}

// Stages balances and ledger entries in the caller's context. The caller commits them together.
public class LeavePolicySyncService(AppDbContext db, IEmployeeAssignmentService assignments, TimeProvider clock)
    : ILeavePolicySyncService
{
    public async Task AllocateOnboardingLeavesAsync(Employee employee, CancellationToken ct = default)
    {
        if (employee.Assignments.Count == 0)
            return;

        var today = await assignments.TodayAsync(employee.OrganizationId, ct);
        var date = employee.JoinedAt > today ? employee.JoinedAt : today;

        // Onboarding stages assignments before the organization navigation is necessarily loaded.
        // Select ownership on the allocation date, using the organization-local clock above.
        var assignment = employee.Assignments.SingleOrDefault(a => a.CancelledAt == null &&
                                                                   a.EffectiveFrom <= date &&
                                                                   (a.EffectiveTo == null || date < a.EffectiveTo));

        if (assignment == null)
            return;

        var branchId = assignment.BranchId;
        var policies = await ResolvePoliciesAsync(employee.OrganizationId, branchId, ct);

        foreach (var policy in policies)
        {
            var balance = await FindBalanceAsync(employee.OrganizationId, employee.Id, (LeaveType)policy.Type, ct);

            if (balance is { DeletedAt: null })
                continue;

            var amount = Math.Min(policy.AccrualRate, policy.MaxBalance);
            balance ??= NewBalance(employee.OrganizationId, employee.Id, (LeaveType)policy.Type);
            balance.DeletedAt = null;
            balance.Balance = amount;

            // Joining on an accrual boundary already grants that period's allowance.
            balance.LastAccrualDate = date;
            AddTransaction(balance, amount, "Initial leave allocation upon onboarding", date, true);
        }
    }

    public async Task PropagatePolicyDiffAsync(LeavePolicy policy,
                                               decimal oldAllowance,
                                               decimal newAllowance,
                                               CancellationToken ct = default)
    {
        var diff = newAllowance - oldAllowance;

        if (diff == 0)
            return;

        var today = await assignments.TodayAsync(policy.OrganizationId, ct);
        var employees = await db.EmployeeAssignments
                                .Where(a => a.OrganizationId == policy.OrganizationId &&
                                            a.CancelledAt == null &&
                                            a.Employee.Status == EmployeeStatus.Active &&
                                            ((a.EffectiveFrom <= today &&
                                              (a.EffectiveTo == null || today < a.EffectiveTo)) ||
                                             (today < a.Employee.JoinedAt && a.EffectiveFrom == a.Employee.JoinedAt)) &&
                                            (policy.BranchId != null
                                                 ? a.BranchId == policy.BranchId
                                                 : !db.LeavePolicies.Any(p
                                                       => p.Id != policy.Id &&
                                                          p.Type == policy.Type &&
                                                          p.BranchId == a.BranchId)))
                                .Select(a => new { Id = a.EmployeeId, a.Employee.JoinedAt })
                                .Distinct()
                                .OrderBy(e => e.Id).ToListAsync(ct);

        foreach (var employee in employees)
        {
            var id = employee.Id;
            await assignments.LockAsync(policy.OrganizationId, id, ct);
            var balance = await FindBalanceAsync(policy.OrganizationId, id, (LeaveType)policy.Type, ct);

            if ((balance == null || balance.DeletedAt != null) && diff < 0)
                continue;

            balance ??= NewBalance(policy.OrganizationId, id, (LeaveType)policy.Type);

            if (balance.DeletedAt != null)
            {
                balance.DeletedAt = null;
                balance.Balance = 0m;
            }
            var newBalance = Math.Max(0m, balance.Balance + diff);
            var change = newBalance - balance.Balance;
            balance.Balance = newBalance;
            AddTransaction(
                balance,
                change,
                $"Policy update: allowance adjusted from {oldAllowance} to {newAllowance}",
                employee.JoinedAt > today ? employee.JoinedAt : today);
        }
    }

    public async Task ClampBalancesForBranchTransferAsync(Employee employee,
                                                          Guid oldBranchId,
                                                          Guid newBranchId,
                                                          CancellationToken ct = default)
    {
        if (oldBranchId == newBranchId)
            return;

        var policies = (await ResolvePoliciesAsync(employee.OrganizationId, newBranchId, ct)).ToDictionary(p => p.Type);
        var name = await db.Branches.Where(b => b.Id == newBranchId).Select(b => b.Name).SingleAsync(ct);
        var today = await assignments.TodayAsync(employee.OrganizationId, ct);
        var balances = await db.LeaveBalances.Where(b => b.EmployeeId == employee.Id).ToListAsync(ct);

        foreach (var balance in balances)
        {
            if (!policies.TryGetValue((LeavePolicyType)balance.LeaveType, out var policy) ||
                balance.Balance <= policy.AccrualRate)
                continue;

            var change = policy.AccrualRate - balance.Balance;
            balance.Balance = policy.AccrualRate;
            AddTransaction(balance, change, $"Balance clamped upon transfer to branch '{name}'", today);
        }
    }

    public async Task ApplyScheduledTransfersAsync(Guid branchId, CancellationToken ct = default)
    {
        var organizationId = db.CurrentOrganizationId!.Value;
        var today = await assignments.TodayAsync(organizationId, ct);
        var due = await db.EmployeeAssignments.Where(a => a.BranchId == branchId &&
                                                          a.CancelledAt == null &&
                                                          a.LeaveBalancesSyncedAt == null &&
                                                          a.EffectiveFrom <= today &&
                                                          (a.EffectiveTo == null || today < a.EffectiveTo) &&
                                                          a.Employee.Status == EmployeeStatus.Active)
                          .Include(a => a.Employee).OrderBy(a => a.EmployeeId).ToListAsync(ct);

        foreach (var assignment in due)
        {
            await assignments.LockAsync(organizationId, assignment.EmployeeId, ct);

            // Reload after acquiring the employee lock: another worker may have completed this transfer.
            await db.Entry(assignment).ReloadAsync(ct);

            if (assignment.LeaveBalancesSyncedAt != null ||
                assignment.CancelledAt != null ||
                assignment.EffectiveFrom > today ||
                (assignment.EffectiveTo != null && assignment.EffectiveTo <= today))
                continue;

            var previous = await db.EmployeeAssignments.Where(a => a.EmployeeId == assignment.EmployeeId &&
                                                                   a.CancelledAt == null &&
                                                                   a.EffectiveFrom < assignment.EffectiveFrom)
                                   .OrderByDescending(a => a.EffectiveFrom).FirstOrDefaultAsync(ct);
            if (previous != null)
                await ClampBalancesForBranchTransferAsync(assignment.Employee, previous.BranchId, branchId, ct);

            if (assignment.Employee.EmployeeCode == null)
            {
                var generator = new EmployeeCodeGeneratorService(db, clock);
                assignment.Employee.EmployeeCode = await generator.GenerateNextCodeAsync(
                                                       organizationId,
                                                       branchId,
                                                       assignment.Employee.JoinedAt,
                                                       ct);
            }
            assignment.LeaveBalancesSyncedAt = clock.GetUtcNow().UtcDateTime;
        }
    }

    public async Task AccrueAsync(Guid branchId, DateOnly localDate, CancellationToken ct = default)
    {
        if (localDate.Day != 1)
            return;

        var organizationId = db.CurrentOrganizationId!.Value;
        var policies = (await ResolvePoliciesAsync(organizationId, branchId, ct))
                       .Where(p => IsBoundary(p, localDate))
                       .ToList();

        if (policies.Count == 0)
            return;

        var today = await assignments.TodayAsync(organizationId, ct);
        var activeAssignments = db.EmployeeAssignments.Where(a => a.BranchId == branchId &&
                                                                  a.CancelledAt == null &&
                                                                  a.Employee.Status == EmployeeStatus.Active &&
                                                                  a.EffectiveFrom <= today &&
                                                                  (a.EffectiveTo == null || today < a.EffectiveTo));
        var employeeIds =
            await activeAssignments.Select(a => a.EmployeeId).Distinct().OrderBy(id => id).ToListAsync(ct);

        foreach (var id in employeeIds)
        {
            await assignments.LockAsync(organizationId, id, ct);

            if (!await activeAssignments.AnyAsync(a => a.EmployeeId == id, ct))
                continue;

            foreach (var policy in policies)
            {
                var balance = await FindBalanceAsync(organizationId, id, (LeaveType)policy.Type, ct);

                if (balance is { DeletedAt: null } && balance.LastAccrualDate >= localDate)
                    continue;

                balance ??= NewBalance(organizationId, id, (LeaveType)policy.Type);

                if (balance.DeletedAt != null)
                {
                    balance.DeletedAt = null;
                    balance.Balance = 0m;
                }

                var carried = Math.Min(balance.Balance, Math.Min(policy.MaxCarryForward, policy.MaxBalance));
                AddTransaction(balance, carried - balance.Balance, "Unused leave lapsed at period end", today);
                var credited = Math.Min(policy.AccrualRate, Math.Max(0m, policy.MaxBalance - carried));
                balance.Balance = carried + credited;
                balance.LastAccrualDate = localDate;

                AddTransaction(
                    balance,
                    credited,
                    policy.Frequency == AccrualFrequency.Yearly
                        ? "Annual leave allocation"
                        : "Periodic leave allocation",
                    today,
                    true);
            }
        }
    }

    private async Task<List<LeavePolicy>> ResolvePoliciesAsync(Guid organizationId, Guid branchId, CancellationToken ct)
    {
        var policies = await db.LeavePolicies.AsNoTracking()
                               .Where(p => p.OrganizationId == organizationId &&
                                           (p.BranchId == null || p.BranchId == branchId))
                               .ToListAsync(ct);

        return policies.GroupBy(p => p.Type).Select(g => g.OrderByDescending(p => p.BranchId.HasValue).First())
                       .ToList();
    }

    private static bool IsBoundary(LeavePolicy policy, DateOnly date)
        => policy.Frequency switch
        {
            AccrualFrequency.Monthly => true,
            AccrualFrequency.Quarterly => (date.Month - 1) % 3 == 0,
            AccrualFrequency.HalfYearly => (date.Month - 1) % 6 == 0,
            AccrualFrequency.Yearly => date.Month == policy.ResetMonth,
            _ => false
        };

    private async Task<LeaveBalance?> FindBalanceAsync(Guid organizationId,
                                                       Guid employeeId,
                                                       LeaveType type,
                                                       CancellationToken ct)
    {
        var balance = db.LeaveBalances.Local.FirstOrDefault(b => b.EmployeeId == employeeId && b.LeaveType == type);
        balance ??= await db.LeaveBalances.IgnoreQueryFilters(["SoftDelete"])
                            .SingleOrDefaultAsync(
                                b => b.OrganizationId == organizationId &&
                                     b.EmployeeId == employeeId &&
                                     b.LeaveType == type,
                                ct);

        return balance;
    }

    private LeaveBalance NewBalance(Guid organizationId, Guid employeeId, LeaveType type)
    {
        var balance = new LeaveBalance { OrganizationId = organizationId, EmployeeId = employeeId, LeaveType = type };
        db.LeaveBalances.Add(balance);

        return balance;
    }

    private void AddTransaction(LeaveBalance balance,
                                decimal change,
                                string note,
                                DateOnly date,
                                bool includeZero = false)
    {
        if (change == 0 && !includeZero)
            return;

        db.LeaveTransactions.Add(
            new()
            {
                OrganizationId = balance.OrganizationId, EmployeeId = balance.EmployeeId, LeaveType = balance.LeaveType,
                Type = change >= 0 ? LeaveTransactionType.Credit : LeaveTransactionType.Debit,
                Change = change, Note = note, AttributionDate = date
            });
    }
}