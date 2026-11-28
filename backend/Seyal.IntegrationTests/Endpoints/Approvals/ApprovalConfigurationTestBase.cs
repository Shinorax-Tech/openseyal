using System.Text.Json;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public abstract class ApprovalConfigurationTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected override bool SeedApprovalConfiguration => false;

    protected HttpClient ScopedClient(Guid[] branches,
                                      Guid[]? departments = null,
                                      bool reports = false,
                                      bool mutation = false)
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.ApprovalsManage);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(AppPermissions.ApprovalsManage, false, branches, departments, reports)
                    }));
            if (mutation)
                c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

    protected async Task<(Department Department, Employee Employee)> SeedSubjectAsync(bool report)
    {
        var department = new Department
            { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Rule department" };
        var user = new User
        {
            OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
            Email = $"{Guid.NewGuid():N}@test.com", FirstName = "Rule", LastName = "Subject"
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
        if (report)
            employee.Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId });
        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(department);
            db.Users.Add(user);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
        });

        return (department, employee);
    }
}