using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Departments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class DeleteDepartmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteDepartment_SoftDelete_Succeeds()
    {
        var deptId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"ToSoftDelete_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var freshDept = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == dept.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDept.xmin);
            deptId = dept.Id;
        });

        var request = new DeleteDepartmentRequest { Id = deptId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDepartmentEndpoint, DeleteDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var queryDept = await FindEntityAsync<Department>(deptId);
        queryDept.ShouldBeNull();

        var softDeleted = await FindEntityAsync<Department>(deptId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteDepartment_Occupied_ReturnsConflict()
    {
        var deptId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"OccupiedDept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);

            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = userId,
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
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshDept = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == dept.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDept.xmin);
            deptId = dept.Id;
        });

        var request = new DeleteDepartmentRequest { Id = deptId };
        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDepartmentEndpoint, DeleteDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("because 1 employee(s) are currently assigned to it");
    }

    [Fact]
    public async Task DeleteDepartment_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var deptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"ConcDept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            deptId = dept.Id;
        });

        var staleToken = "\"9999999\"";
        var request = new DeleteDepartmentRequest { Id = deptId, IfMatch = staleToken };
        var client = CreateIdempotentClient(staleToken);

        var (rsp, _) =
            await client.DELETEAsync<DeleteDepartmentEndpoint, DeleteDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}