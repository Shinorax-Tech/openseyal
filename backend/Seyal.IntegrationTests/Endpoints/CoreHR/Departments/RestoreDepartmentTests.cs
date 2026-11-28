using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Departments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class RestoreDepartmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreDepartment_SoftDeleted_Succeeds()
    {
        var deptId = Guid.Empty;
        uint token = 0;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId,
                BranchId = DefaultBranchId,
                Name = $"ToRestore_{Guid.NewGuid():N}",
                DeletedAt = DateTime.UtcNow
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            deptId = dept.Id;
            token = dept.xmin;
        });

        var request = new RestoreDepartmentRequest { Id = deptId };
        var client = CreateIdempotentClient(token.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreDepartmentEndpoint, RestoreDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restoredDept = await FindEntityAsync<Department>(deptId);
        restoredDept.ShouldNotBeNull();
        restoredDept.DeletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task RestoreDepartment_DuplicateActiveName_ReturnsConflict()
    {
        var deletedId = Guid.Empty;
        uint token = 0;
        var sharedName = $"ConflictRestore_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var deletedDept = new Department
            {
                OrganizationId = DefaultOrganizationId,
                BranchId = DefaultBranchId,
                Name = sharedName,
                DeletedAt = DateTime.UtcNow
            };

            var activeDept = new Department
            {
                OrganizationId = DefaultOrganizationId,
                BranchId = DefaultBranchId,
                Name = sharedName
            };

            await db.Departments.AddRangeAsync(deletedDept, activeDept);
            await db.SaveChangesAsync();
            deletedId = deletedDept.Id;
            token = deletedDept.xmin;
        });

        var request = new RestoreDepartmentRequest { Id = deletedId };
        var client = CreateIdempotentClient(token.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreDepartmentEndpoint, RestoreDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain(
            "Cannot restore because another active department with this name already exists in this branch.");
    }
}