using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Departments;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class GetDepartmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDepartment_Success_ReturnsProjectedEmployeeCount()
    {
        var deptId = Guid.Empty;
        var deptName = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"CountTest_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);

            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u1);

            var e1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                        DepartmentId = dept.Id
                    }
                ]
            };
            db.Employees.Add(e1);

            await db.SaveChangesAsync();
            deptId = dept.Id;
            deptName = dept.Name;
        });

        var request = new GetDepartmentRequest { Id = deptId };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetDepartmentEndpoint, GetDepartmentRequest, DepartmentResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(deptId);
        res.Name.ShouldBe(deptName);
        res.BranchId.ShouldBe(DefaultBranchId);
        res.BranchName.ShouldNotBeNullOrWhiteSpace();
        res.EmployeeCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetDepartment_OutsideBranchScope_ReturnsNotFound()
    {
        var otherDeptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch
                { Id = Guid.NewGuid(), OrganizationId = DefaultOrganizationId, Name = "Other HQ", Code = "OHQ" };
            db.Branches.Add(otherBranch);

            var otherDept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = otherBranch.Id, Name = "Hidden Department" };
            db.Departments.Add(otherDept);
            await db.SaveChangesAsync();
            otherDeptId = otherDept.Id;
        });

        var request = new GetDepartmentRequest { Id = otherDeptId };
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.EmployeesRead, false, [DefaultBranchId]) }));
        });

        var (rsp, _) = await client.GETAsync<GetDepartmentEndpoint, GetDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        rsp.Headers.ETag.ShouldBeNull();
    }
}