using System.Text.Json;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public abstract class RoleGrantTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected async Task<GrantFixture> SeedGrantsAsync()
    {
        var department = new Department
            { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Target department" };
        var sibling = new Department
            { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Sibling department" };
        var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other branch", Code = "OTHER" };
        var user = new User
        {
            OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
            Email = $"{Guid.NewGuid():N}@test.com"
        };
        var employee = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = user.Id,
            JoinedAt = new(2010, 1, 1),
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1), BranchId = DefaultBranchId,
                    DepartmentId = department.Id
                }
            ]
        };
        var grants = new Dictionary<string, UserRole>();
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.Departments.AddRange(department, sibling);
            db.Users.Add(user);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();

            void Add(string name,
                     Guid? grantBranch,
                     Guid? grantDepartment = null,
                     bool reports = false,
                     bool assignable = true,
                     string permission = AppPermissions.LeavesRead,
                     bool archivedPermission = false)
            {
                var role = new Role
                {
                    OrganizationId = DefaultOrganizationId, Name = name, IsScopedAssignable = assignable,
                    Permissions = [new() { PermissionName = permission }]
                };

                if (archivedPermission)
                {
                    role.Permissions.Add(
                        new() { PermissionName = AppPermissions.PayrollManage, DeletedAt = DateTime.UtcNow });
                }
                var grant = new UserRole
                {
                    OrganizationId = DefaultOrganizationId, UserId = user.Id, Role = role,
                    BranchId = grantBranch, DepartmentId = grantDepartment, DirectReportsOnly = reports
                };
                db.UserRoles.Add(grant);
                grants.Add(name, grant);
            }

            Add("Branch", DefaultBranchId);
            Add("Department", DefaultBranchId, department.Id);
            Add("OtherDepartment", DefaultBranchId, sibling.Id);
            Add("OtherBranch", branch.Id);
            Add("Escalation", DefaultBranchId, permission: AppPermissions.PayrollManage);
            Add("Fixed", DefaultBranchId, assignable: false);
            Add("Global", null);
            Add("Reports", null, reports: true);
            Add("ArchivedPermission", DefaultBranchId, archivedPermission: true);
            await db.SaveChangesAsync();
        });

        return new(employee, department, grants);
    }

    protected HttpClient DelegateClient(Guid departmentId,
                                        bool departmentPermissions = false,
                                        bool global = false,
                                        bool readOnly = false,
                                        bool globalRead = false)
        => CreateClient(c =>
        {
            PermissionScopeClaim[] scopes = global
                                                ?
                                                [
                                                    new(AppPermissions.RolesManage, true, []),
                                                    new(AppPermissions.EmployeesRead, true, [])
                                                ]
                                                : readOnly
                                                    ? [new(AppPermissions.EmployeesRead, false, [DefaultBranchId])]
                                                    :
                                                    [
                                                        new(
                                                            AppPermissions.RoleAssignmentsManage,
                                                            false,
                                                            [DefaultBranchId]),
                                                        new(
                                                            AppPermissions.EmployeesRead,
                                                            globalRead,
                                                            globalRead ? [] : [DefaultBranchId]),
                                                        new(
                                                            AppPermissions.LeavesRead,
                                                            false,
                                                            departmentPermissions ? [] : [DefaultBranchId],
                                                            departmentPermissions ? [departmentId] : [])
                                                    ];
            c.DefaultRequestHeaders.Add("X-Test-Permissions", string.Join(',', scopes.Select(s => s.Permission)));
            c.DefaultRequestHeaders.Add("X-Test-PermissionScopes", JsonSerializer.Serialize(scopes));
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

    protected static RoleAssignmentDenialCode? ExpectedDenial(string role, bool departmentPermissions = false)
        => role switch
        {
            "Branch" or "OtherDepartment" when departmentPermissions => RoleAssignmentDenialCode
                .RolePermissionsOutsideManagementScope,
            "Branch" or "Department" or "OtherDepartment" => null,
            "OtherBranch" => RoleAssignmentDenialCode.GrantOutsideManagementScope,
            "Escalation" or "ArchivedPermission" => RoleAssignmentDenialCode.RolePermissionsOutsideManagementScope,
            "Fixed" => RoleAssignmentDenialCode.RoleNotScopedAssignable,
            "Global" => RoleAssignmentDenialCode.GlobalGrantRequiresGlobalRolesManage,
            "Reports" => RoleAssignmentDenialCode.DirectReportsGrantRequiresGlobalRolesManage,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };

    protected sealed record GrantFixture(Employee Employee, Department Department, Dictionary<string, UserRole> Grants);
}