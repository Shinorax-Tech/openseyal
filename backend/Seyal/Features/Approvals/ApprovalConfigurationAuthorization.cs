using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

internal sealed record ConfigurationScope(Guid? EmployeeId, Guid? DepartmentId, Guid? BranchId);

/// <summary>Resolves current ownership once per response page and shares mutation authorization decisions.</summary>
internal sealed class ApprovalConfigurationAuthorization(UserPermissionScope scope,
                                                         IReadOnlyDictionary<Guid, ApprovalConfigurationAuthorization.
                                                             EmployeeOwner> employees,
                                                         IReadOnlyDictionary<Guid, Guid> departments)
{
    public static async Task<ApprovalConfigurationAuthorization> LoadAsync(AppDbContext db,
                                                                           ICurrentUserService user,
                                                                           IEnumerable<ConfigurationScope>
                                                                               configurations,
                                                                           CancellationToken ct)
    {
        var rows = configurations.ToList();
        var employeeIds = rows.Where(r => r.EmployeeId.HasValue).Select(r => r.EmployeeId!.Value).Distinct().ToArray();
        var departmentIds = rows.Where(r => !r.EmployeeId.HasValue && r.DepartmentId.HasValue)
                                .Select(r => r.DepartmentId!.Value).Distinct().ToArray();
        var employees = employeeIds.Length == 0
                            ? new()
                            : await db.Employees.Where(e => employeeIds.Contains(e.Id))
                                      .Select(e => new EmployeeOwner(
                                          e.Id,
                                          e.BranchId,
                                          e.DepartmentId,
                                          e.Supervisors.Any(s => s.SupervisorId == user.EmployeeId)))
                                      .ToDictionaryAsync(e => e.Id, ct);
        var departments = departmentIds.Length == 0
                              ? new()
                              : await db.Departments.Where(d => departmentIds.Contains(d.Id))
                                        .ToDictionaryAsync(d => d.Id, d => d.BranchId, ct);

        return new(user.GetScope(AppPermissions.ApprovalsManage), employees, departments);
    }

    public ApprovalConfigurationDenialCode? DenialReason(ConfigurationScope configuration)
    {
        var branch = configuration.BranchId;
        var department = configuration.DepartmentId;
        var report = false;

        if (configuration.EmployeeId.HasValue)
        {
            if (!employees.TryGetValue(configuration.EmployeeId.Value, out var owner))
                return ApprovalConfigurationDenialCode.InvalidEmployee;

            branch = owner.BranchId;
            department = owner.DepartmentId;
            report = owner.IsDirectReport;
        }
        else if (department.HasValue)
        {
            if (!departments.TryGetValue(department.Value, out var ownerBranch))
                return ApprovalConfigurationDenialCode.InvalidDepartment;

            branch = ownerBranch;
        }

        if (scope.Allows(branch, department, report))
            return null;

        return configuration.EmployeeId == null && configuration.DepartmentId == null && configuration.BranchId == null
                   ? ApprovalConfigurationDenialCode.OrganizationDefaultRequiresGlobalApprovalsManage
                   : ApprovalConfigurationDenialCode.ApprovalConfigurationOutsideManagementScope;
    }

    public static async Task PopulateAsync(AppDbContext db,
                                           ICurrentUserService user,
                                           IEnumerable<ApprovalConfigurationResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.ToList();
        var authorization = await LoadAsync(
                                db,
                                user,
                                rows.Select(r => new ConfigurationScope(r.EmployeeId, r.DepartmentId, r.BranchId)),
                                ct);

        foreach (var row in rows)
        {
            var denial = row.DeletedAt.HasValue
                             ? ApprovalConfigurationDenialCode.RecordDeleted
                             : authorization.DenialReason(new(row.EmployeeId, row.DepartmentId, row.BranchId));
            row.CanEdit = row.CanDelete = denial == null;
            row.EditDenialReason = row.DeleteDenialReason = denial;
        }
    }

    internal sealed record EmployeeOwner(Guid Id, Guid? BranchId, Guid? DepartmentId, bool IsDirectReport);
}