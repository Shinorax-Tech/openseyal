using System.Globalization;
using System.Linq.Expressions;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public static class OnboardingValidation
{
    public static Expression<Func<Role, bool>> DelegatableRoles(ICurrentUserService user,
                                                                Guid? branch,
                                                                Guid? department,
                                                                bool reports)
    {
        var global = user.GetScope(AppPermissions.RolesManage).IsGlobal;
        var canManage = user.GetScope(AppPermissions.EmployeesManage).Allows(branch, department);
        var permissions = AppPermissions.All.Where(p => user.GetScope(p).Allows(branch, department)).ToArray();

        return role => global ||
                       (role.Name != AppRoles.Admin &&
                        role.IsScopedAssignable &&
                        branch.HasValue &&
                        !reports &&
                        canManage &&
                        role.Permissions.All(p => permissions.Contains(p.PermissionName)));
    }

    public static bool CanDelegate(ICurrentUserService user, Role role, Guid? branch, Guid? department, bool reports)
        => DelegatableRoles(user, branch, department, reports).Compile()(role);

    // Also runs at acceptance; no inviter claims are used by the trusted reconciliation path.
    public static async Task ValidateAsync(AppDbContext db,
                                           Invitation invitation,
                                           ICurrentUserService? actor,
                                           CancellationToken ct)
    {
        if (invitation.BranchId == Guid.Empty ||
            invitation.BranchId == null ||
            invitation.DepartmentId == null ||
            invitation.DesignationId == null ||
            invitation.ShiftId == null ||
            invitation.WorkWeekProfileId == null ||
            invitation.DepartmentId == Guid.Empty ||
            invitation.DesignationId == Guid.Empty ||
            invitation.ShiftId == Guid.Empty ||
            invitation.WorkWeekProfileId == Guid.Empty ||
            invitation.JoinedAt == null ||
            invitation.JoinedAt == default(DateOnly))
            throw new ApiException(400, "A complete initial assignment and joining date are required.");

        actor?.EnsureScope(AppPermissions.EmployeesManage, invitation.BranchId, invitation.DepartmentId);
        await TransferRules.ValidateTargetAsync(
            db,
            new()
            {
                BranchId = invitation.BranchId.Value, DepartmentId = invitation.DepartmentId,
                DesignationId = invitation.DesignationId, ShiftId = invitation.ShiftId,
                WorkWeekProfileId = invitation.WorkWeekProfileId
            },
            ct);
        var grants = invitation.RoleAssignments.ToArray();

        if (grants.Length == 0 ||
            grants.Select(g => (g.RoleId, g.BranchId, g.DepartmentId, g.DirectReportsOnly))
                  .Distinct().Count() !=
            grants.Length)
            throw new ApiException(400, "At least one unique role assignment is required.");

        foreach (var grant in grants)
        {
            var role = await db.Roles.Include(r => r.Permissions).SingleOrDefaultAsync(r => r.Id == grant.RoleId, ct) ??
                       throw new ApiException(400, "Invalid role.");

            if (grant.BranchId == Guid.Empty ||
                grant.DepartmentId == Guid.Empty ||
                (grant.DepartmentId.HasValue && !grant.BranchId.HasValue) ||
                (grant.DirectReportsOnly && (grant.BranchId.HasValue || grant.DepartmentId.HasValue)) ||
                (role.Name == AppRoles.Admin &&
                 (grant.BranchId.HasValue || grant.DepartmentId.HasValue || grant.DirectReportsOnly)))
                throw new ApiException(400, "Invalid role scope; Admin must be global.");
            if (grant.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == grant.BranchId, ct))
                throw new ApiException(400, "Invalid role branch.");
            if (grant.DepartmentId.HasValue &&
                !await db.Departments.AnyAsync(d => d.Id == grant.DepartmentId && d.BranchId == grant.BranchId, ct))
                throw new ApiException(400, "Role department must belong to its branch.");
            if (actor != null && !CanDelegate(actor, role, grant.BranchId, grant.DepartmentId, grant.DirectReportsOnly))
                throw new ApiException(403, "Delegated assignment exceeds your permission scope.");
        }

        if (invitation.Supervisors.Select(s => s.SupervisorId).Distinct().Count() != invitation.Supervisors.Count)
            throw new ApiException(400, "Supervisors must be unique.");

        foreach (var link in invitation.Supervisors)
        {
            if (!Enum.IsDefined(link.Type))
                throw new ApiException(400, "Invalid supervisor type.");

            var query = db.Employees.Where(e
                => e.Status == EmployeeStatus.Active && e.User.OrganizationId == invitation.OrganizationId);
            if (actor != null)
                query = query.AuthorizeScope(actor, AppPermissions.EmployeesManage);

            if (!await query.AnyAsync(e => e.Id == link.SupervisorId, ct))
                throw new ApiException(400, "Supervisor is unavailable or outside your scope.");
        }

        if (!string.IsNullOrWhiteSpace(invitation.CustomEmployeeCode))
        {
            var code = invitation.CustomEmployeeCode.ToUpper(CultureInfo.InvariantCulture);

            if (await db.Employees.AnyAsync(e => e.EmployeeCode != null && e.EmployeeCode.ToUpper() == code, ct) ||
                await db.Invitations.AnyAsync(
                    i => i.Id != invitation.Id &&
                         i.Status == InvitationStatus.Pending &&
                         i.CustomEmployeeCode != null &&
                         i.CustomEmployeeCode.ToUpper() == code,
                    ct))
            {
                throw new ApiException(
                    409,
                    "The custom employee code is already assigned or reserved in this organization.");
            }
        }
    }
}