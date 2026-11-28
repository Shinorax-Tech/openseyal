using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Common.Lookups;

internal static class OrganizationLookupQueries
{
    public static IQueryable<LookupScope>? FilterRows(AppDbContext db, ICurrentUserService user, LookupContext context)
    {
        switch (context)
        {
            case LookupContext.DepartmentFilter:
                RequireAny(user, AppPermissions.DepartmentsManage, AppPermissions.EmployeesRead);

                return db.Departments.AuthorizeAnyScope(
                             user,
                             [AppPermissions.DepartmentsManage, AppPermissions.EmployeesRead])
                         .Select(d => new LookupScope
                             { BranchId = d.BranchId, DepartmentId = d.Id, EmployeeId = null });
            case LookupContext.DesignationFilter:
                RequireAny(user, AppPermissions.DesignationsManage, AppPermissions.EmployeesRead);

                return db.Designations.AuthorizeAnyScope(
                             user,
                             [AppPermissions.DesignationsManage, AppPermissions.EmployeesRead])
                         .Select(d => new LookupScope
                             { BranchId = d.Department.BranchId, DepartmentId = d.DepartmentId, EmployeeId = null });
            case LookupContext.ApprovalConfigurationFilter:
                RequireAny(user, AppPermissions.ApprovalsManage);

                return ApprovalConfigurationAccess.Visible(db, user).Select(c => new LookupScope
                {
                    BranchId = c.BranchId ?? (c.Department != null ? c.Department.BranchId : c.Employee!.BranchId),
                    DepartmentId = c.DepartmentId ?? (c.Employee != null ? c.Employee.DepartmentId : null),
                    EmployeeId = c.EmployeeId
                });
            default:
                return null;
        }
    }

    public static IQueryable<LookupOption> TargetChoices(AppDbContext db,
                                                         ICurrentUserService user,
                                                         LookupRequest req,
                                                         string kind)
    {
        var permission = req.Context switch
        {
            LookupContext.DepartmentTarget => AppPermissions.DepartmentsManage,
            LookupContext.DesignationTarget => AppPermissions.DesignationsManage,
            _ => AppPermissions.ApprovalsManage
        };
        RequireAny(user, permission);

        // Creation of a department or a branch-level approval rule requires authority over the whole branch.
        // Designations instead select a department, so branch choices are navigation to eligible departments.
        var departments = db.Departments.AuthorizeScope(user, permission);
        if (req.BranchId.HasValue)
            departments = departments.Where(d => d.BranchId == req.BranchId);
        if (req.DepartmentId.HasValue)
            departments = departments.Where(d => d.Id == req.DepartmentId);

        if (kind == "departments")
            return departments.Select(d => new LookupOption { Id = d.Id, Name = d.Name });

        if (kind == "branches")
        {
            var branches = req.Context == LookupContext.DesignationTarget
                               ? db.Branches.Where(b => departments.Any(d => d.BranchId == b.Id))
                               : db.Branches.AuthorizeScope(user, permission);
            if (req.BranchId.HasValue)
                branches = branches.Where(b => b.Id == req.BranchId);
            if (req.DepartmentId.HasValue)
                branches = branches.Where(b => departments.Any(d => d.BranchId == b.Id));

            return branches.Select(b => new LookupOption { Id = b.Id, Name = b.Name });
        }

        // Only approval configuration mutations accept an employee scope. Organization records have no employee target.
        var employees = db.Employees.AuthorizeScope(user, permission);
        if (req.Context != LookupContext.ApprovalConfigurationTarget)
            employees = employees.Where(e => false);
        if (req.BranchId.HasValue)
            employees = employees.Where(e => e.BranchId == req.BranchId);
        if (req.DepartmentId.HasValue)
            employees = employees.Where(e => e.DepartmentId == req.DepartmentId);

        return employees.Select(e => new LookupOption
        {
            Id = e.Id,
            Name = e.User.FirstName +
                   " " +
                   e.User.LastName +
                   (e.EmployeeCode == null ? "" : " (" + e.EmployeeCode + ")")
        });
    }

    private static void RequireAny(ICurrentUserService user, params string[] permissions)
    {
        if (!permissions.Any(user.HasPermission))
            throw new ApiException(403, "No access to the consuming operation.");
    }
}