using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Departments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class UpdateDepartmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateDepartment_ValidRequest_Succeeds()
    {
        var deptId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Old Name" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var freshDept = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == dept.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDept.xmin);
            deptId = dept.Id;
        });

        var request = new UpdateDepartmentRequest
        {
            Id = deptId,
            Name = "New Name"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PATCHAsync<UpdateDepartmentEndpoint, UpdateDepartmentRequest, DepartmentResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Name.ShouldBe(request.Name);
        res.BranchId.ShouldBe(DefaultBranchId);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updated = await ExecuteDbContextAsync(async db =>
                          await db.Departments.AsNoTracking().FirstAsync(d => d.Id == deptId));
        updated.Name.ShouldBe("New Name");
    }

    [Fact]
    public async Task UpdateDepartment_DuplicateName_ReturnsConflict()
    {
        var targetDeptId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetDept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Source Dept" };
            var existingDept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Taken Name" };
            await db.Departments.AddRangeAsync(targetDept, existingDept);
            await db.SaveChangesAsync();

            var freshDept = await db.Departments.AsNoTracking().FirstAsync(d => d.Id == targetDept.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDept.xmin);
            targetDeptId = targetDept.Id;
        });

        var request = new UpdateDepartmentRequest
        {
            Id = targetDeptId,
            Name = "Taken Name" // Attempting to rename to an existing name
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateDepartmentEndpoint, UpdateDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Another department with this name already exists in this branch.");
    }

    [Fact]
    public async Task UpdateDepartment_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        var deptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Concurrency Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            deptId = dept.Id;
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpdateDepartmentRequest
        {
            Id = deptId,
            Name = "Attempted Update"
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateDepartmentEndpoint, UpdateDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}