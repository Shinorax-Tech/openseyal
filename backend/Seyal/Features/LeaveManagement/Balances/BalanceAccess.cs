using System.Security.Claims;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

internal static class BalanceAccess
{
    public const string ManagementPermission = AppPermissions.LeavesManage;

    public static IQueryable<LeaveBalance> Managed(this IQueryable<LeaveBalance> query, ICurrentUserService user)
        => query.AuthorizeScope(user, ManagementPermission);

    public static IQueryable<Employee> Managed(this IQueryable<Employee> query, ICurrentUserService user)
        => query.AuthorizeScope(user, ManagementPermission);

    public static IQueryable<Guid> DuplicateIds(AppDbContext db)
        => from original in db.LeaveBalances.IgnoreQueryFilters(["SoftDelete"])
           join active in db.LeaveBalances.Where(b => b.DeletedAt == null)
               on new { original.EmployeeId, original.LeaveType } equals new { active.EmployeeId, active.LeaveType }
           where original.Id != active.Id
           select original.Id;

    public static IQueryable<Guid> EmployeesWithOpenEncashment(AppDbContext db)
        => db.OrganizationLeaveEncashmentSnapshots
             .Where(s => s.Days > 0m &&
                         s.State != OrganizationLeaveEncashmentState.Released &&
                         s.PaySlip.PayrollRun != null &&
                         s.PaySlip.PayrollRun.Status != PayrollRunStatus.Paid)
             .Select(s => s.EmployeeId)
             .Union(
                 db.StatutoryLeaveCashouts
                   .Where(s => s.Days > 0m &&
                               s.State != StatutoryLeaveCashoutState.Released &&
                               (s.PaySlip == null ||
                                s.PaySlip.PayrollRun == null ||
                                s.PaySlip.PayrollRun.Status != PayrollRunStatus.Paid))
                   .Select(s => s.EmployeeId));

    public static IQueryable<Guid> EmployeesWithStatutoryBalance(AppDbContext db)
        => db.StatutoryLeaveLots.Where(l => l.RemainingDays > 0m || l.PayableDays > 0m).Select(l => l.EmployeeId);

    public static async Task PopulateAsync(AppDbContext db,
                                           ICurrentUserService user,
                                           ClaimsPrincipal principal,
                                           IEnumerable<EmployeeBalanceResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.ToList();

        if (rows.Count == 0)
            return;

        var ids = rows.Select(r => r.Id).ToArray();
        var employeeIds = rows.Select(r => r.EmployeeId).Distinct().ToArray();
        var managedEmployees = await db.Employees.Managed(user).Where(e => employeeIds.Contains(e.Id))
                                       .Select(e => e.Id).ToHashSetAsync(ct);
        var managed = await db.LeaveBalances.Managed(user).Where(b => ids.Contains(b.Id))
                              .Select(b => b.Id).ToHashSetAsync(ct);
        var restorable = await db.LeaveBalances.Managed(user).IgnoreQueryFilters(["SoftDelete"])
                                 .Where(b => ids.Contains(b.Id) && b.DeletedAt != null).Select(b => b.Id)
                                 .ToHashSetAsync(ct);
        var duplicates = rows.Any(r => r.DeletedAt.HasValue)
                             ? await DuplicateIds(db).Where(id => ids.Contains(id)).ToHashSetAsync(ct)
                             : [];
        var encashment = rows.Any(r => r.LeaveType == LeaveType.Earned && r.DeletedAt == null)
                             ? await EmployeesWithOpenEncashment(db).Where(id => employeeIds.Contains(id))
                                                                    .ToHashSetAsync(ct)
                             : [];
        var statutory = rows.Any(r => r.LeaveType == LeaveType.Earned && r.DeletedAt == null)
                            ? await EmployeesWithStatutoryBalance(db).Where(id => employeeIds.Contains(id))
                                                                     .ToHashSetAsync(ct)
                            : [];
        var manager = principal.HasClaim("permissions", ManagementPermission);

        foreach (var row in rows)
        {
            row.EditDenialReason = RecordActionRules.Active(
                row.DeletedAt,
                manager,
                managed.Contains(row.Id) && managedEmployees.Contains(row.EmployeeId));
            row.DeleteDenialReason = RecordActionRules.Active(row.DeletedAt, manager, managed.Contains(row.Id));
            if (row.DeleteDenialReason == null &&
                row.LeaveType == LeaveType.Earned &&
                encashment.Contains(row.EmployeeId))
                row.DeleteDenialReason = RecordActionDenialCode.LeaveEncashmentInProgress;
            if (row.DeleteDenialReason == null &&
                row.LeaveType == LeaveType.Earned &&
                statutory.Contains(row.EmployeeId))
                row.DeleteDenialReason = RecordActionDenialCode.StatutoryLeaveBalance;
            row.RestoreDenialReason = RecordActionRules.Restore(
                row.DeletedAt,
                manager,
                restorable.Contains(row.Id),
                duplicates.Contains(row.Id) ? RecordActionDenialCode.BalanceAlreadyExists : null);
            row.CanEdit = row.EditDenialReason == null;
            row.CanDelete = row.DeleteDenialReason == null;
            row.CanRestore = row.RestoreDenialReason == null;
        }
    }
}