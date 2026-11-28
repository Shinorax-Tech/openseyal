using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Common.Lookups;

internal static class RoleAssignmentLookupQueries
{
    public static IQueryable<LookupOption> Choices(AppDbContext db,
                                                   ICurrentUserService user,
                                                   LookupRequest req,
                                                   string kind)
    {
        var global = user.GetScope(AppPermissions.RolesManage).IsGlobal;

        if (!global && !user.HasPermission(AppPermissions.RoleAssignmentsManage))
            throw new ApiException(403, "No access to role assignment management.");

        var departments =
            global ? db.Departments : db.Departments.AuthorizeScope(user, AppPermissions.RoleAssignmentsManage);
        if (req.BranchId.HasValue)
            departments = departments.Where(d => d.BranchId == req.BranchId);
        if (req.DepartmentId.HasValue)
            departments = departments.Where(d => d.Id == req.DepartmentId);

        if (kind == "departments")
            return departments.Select(d => new LookupOption { Id = d.Id, Name = d.Name });

        if (kind == "branches")
        {
            var scope = user.GetScope(AppPermissions.RoleAssignmentsManage);
            var branches = scope.AllowedBranchIds.ToArray();

            return db.Branches.Where(b
                         => (global ||
                             scope.IsGlobal ||
                             branches.Contains(b.Id) ||
                             departments.Any(d => d.BranchId == b.Id)) &&
                            (!req.BranchId.HasValue || b.Id == req.BranchId) &&
                            (!req.DepartmentId.HasValue || departments.Any(d => d.BranchId == b.Id)))
                     .Select(b => new LookupOption { Id = b.Id, Name = b.Name });
        }
        var employees = RoleAssignmentService.EditableEmployees(db, user, true);
        if (req.BranchId.HasValue)
            employees = employees.Where(e => e.BranchId == req.BranchId);
        if (req.DepartmentId.HasValue)
            employees = employees.Where(e => e.DepartmentId == req.DepartmentId);

        return employees.Select(e => new LookupOption
        {
            Id = e.Id, Name = e.User.FirstName +
                              " " +
                              e.User.LastName +
                              (e.EmployeeCode == null ? "" : " (" + e.EmployeeCode + ")")
        });
    }
}