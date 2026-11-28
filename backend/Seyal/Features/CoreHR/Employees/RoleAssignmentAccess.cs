using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees;

internal static class RoleAssignmentAccess
{
    public static RoleAssignmentDenialCode? DelegationDenial(ICurrentUserService user,
                                                             Guid? branch,
                                                             Guid? department,
                                                             bool directReports,
                                                             Role role)
    {
        if (user.GetScope(AppPermissions.RolesManage).IsGlobal)
            return null;
        if (directReports)
            return RoleAssignmentDenialCode.DirectReportsGrantRequiresGlobalRolesManage;
        if (!branch.HasValue)
            return RoleAssignmentDenialCode.GlobalGrantRequiresGlobalRolesManage;
        if (!role.IsScopedAssignable)
            return RoleAssignmentDenialCode.RoleNotScopedAssignable;
        if (!user.GetScope(AppPermissions.RoleAssignmentsManage).Allows(branch, department))
            return RoleAssignmentDenialCode.GrantOutsideManagementScope;
        if (!role.Permissions.All(p => user.GetScope(p.PermissionName).Allows(branch, department)))
            return RoleAssignmentDenialCode.RolePermissionsOutsideManagementScope;

        return null;
    }

    public static IQueryable<UserRole> ActiveGlobalAdmins(AppDbContext db)
        => db.UserRoles.Where(g => g.Role.Name == AppRoles.Admin && g.BranchId == null && g.User.DeletedAt == null);

    public static async Task PopulateAsync(AppDbContext db,
                                           ICurrentUserService user,
                                           Guid employeeId,
                                           IEnumerable<RoleAssignmentResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.ToList();

        if (rows.Count == 0)
            return;

        var ids = rows.Select(r => r.Id).ToArray();

        // Replacement examines archived permission rows on existing grants too. Preserve that exact subset rule,
        // while returning capabilities only for active grants/roles and keeping the organization filter enabled.
        var grants = await db.UserRoles.IgnoreQueryFilters(["SoftDelete"]).AsNoTracking()
                             .Where(g => ids.Contains(g.Id) && g.DeletedAt == null && g.Role.DeletedAt == null)
                             .Include(g => g.Role).ThenInclude(r => r.Permissions).ToDictionaryAsync(g => g.Id, ct);
        var global = user.GetScope(AppPermissions.RolesManage).IsGlobal;
        var target = await db.Employees.Where(e => e.Id == employeeId)
                             .Select(e => (Guid?)e.UserId).SingleOrDefaultAsync(ct);
        var canAccessEmployee = await RoleAssignmentService.EditableEmployees(db, user)
                                                           .AnyAsync(e => e.Id == employeeId, ct);
        var adminCounts = rows.Any(r => r.RoleName == AppRoles.Admin && r.BranchId == null)
                              ? await ActiveGlobalAdmins(db)
                                      .GroupBy(g => g.RoleId).Select(g => new { Id = g.Key, Count = g.Count() })
                                      .ToDictionaryAsync(g => g.Id, g => g.Count, ct)
                              : new();

        foreach (var row in rows)
        {
            RoleAssignmentDenialCode? denial;

            if (!grants.TryGetValue(row.Id, out var grant) || !target.HasValue || grant.UserId != target.Value)
                denial = RoleAssignmentDenialCode.GrantUnavailable;
            else if (!global && !user.HasPermission(AppPermissions.RoleAssignmentsManage))
                denial = RoleAssignmentDenialCode.RoleAssignmentsManageRequired;
            else if (!global && grant.UserId == user.UserId)
                denial = RoleAssignmentDenialCode.DelegatedSelfEditForbidden;
            else if (!canAccessEmployee)
                denial = RoleAssignmentDenialCode.EmployeeOutsideManagementScope;
            else
            {
                denial = DelegationDenial(
                    user,
                    grant.BranchId,
                    grant.DepartmentId,
                    grant.DirectReportsOnly,
                    grant.Role);
                if (denial == null &&
                    grant.Role.Name == AppRoles.Admin &&
                    grant.BranchId == null &&
                    adminCounts.GetValueOrDefault(grant.RoleId) <= 1)
                    denial = RoleAssignmentDenialCode.LastGlobalAdmin;
            }
            row.CanEdit = row.CanDelete = denial == null;
            row.EditDenialReason = row.DeleteDenialReason = denial;
        }
    }
}