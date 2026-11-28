using System.Text.Json;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;

namespace Seyal.IntegrationTests.Endpoints.Common.Lookups;

public abstract class LookupTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected HttpClient ScopedClient(string permission, Guid[] branches, Guid[]? departments = null)
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                        { new PermissionScopeClaim(permission, false, branches, departments) }));
        });

    protected async Task<(Branch Branch, Department Department, Employee Employee)> SeedAsync(string name,
        bool report = false,
        Branch? existingBranch = null)
    {
        var branch = existingBranch ??
                     new Branch
                     {
                         OrganizationId = DefaultOrganizationId, Name = name, Code = Guid.NewGuid().ToString("N")[..8]
                     };
        var department = new Department
            { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, Name = name + " department" };
        var user = new User
        {
            OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
            Email = $"{Guid.NewGuid():N}@test.com", FirstName = name, LastName = "Worker"
        };
        var employee = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = user.Id,
            JoinedAt = new(2010, 1, 1),
            Status = EmployeeStatus.Active,
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1), BranchId = branch.Id,
                    DepartmentId = department.Id
                }
            ]
        };
        if (report)
            employee.Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
        await ExecuteDbContextAsync(async db =>
        {
            if (existingBranch == null)
                db.Branches.Add(branch);
            db.Departments.Add(department);
            db.Users.Add(user);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
        });

        return (branch, department, employee);
    }
}