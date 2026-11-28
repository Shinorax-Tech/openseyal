using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Designations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class CreateDesignationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateDesignation_Root_Succeeds()
    {
        var deptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Exec Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            deptId = dept.Id;
        });

        var request = new CreateDesignationRequest
        {
            Title = "Chief Executive Officer",
            DepartmentId = deptId,
            ParentDesignationId = null
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateDesignationEndpoint, CreateDesignationRequest, DesignationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetDesignationEndpoint, GetDesignationRequest, DesignationResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var designation = await FindEntityAsync<Designation>(res.Id);
        designation.ShouldNotBeNull();
        designation.Title.ShouldBe("Chief Executive Officer");
        designation.DepartmentId.ShouldBe(deptId);
        designation.ParentDesignationId.ShouldBeNull();
    }

    [Fact]
    public async Task CreateDesignation_SubDesignation_Succeeds()
    {
        var deptId = Guid.Empty;
        var parentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Management Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var parent = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Director_{Guid.NewGuid():N}"
            };
            db.Designations.Add(parent);
            await db.SaveChangesAsync();

            deptId = dept.Id;
            parentId = parent.Id;
        });

        var request = new CreateDesignationRequest
        {
            Title = "Manager",
            DepartmentId = deptId,
            ParentDesignationId = parentId
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateDesignationEndpoint, CreateDesignationRequest, DesignationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);

        var designation = await FindEntityAsync<Designation>(res.Id);
        designation.ShouldNotBeNull();
        designation.Title.ShouldBe("Manager");
        designation.DepartmentId.ShouldBe(deptId);
        designation.ParentDesignationId.ShouldBe(parentId);
    }

    [Fact]
    public async Task CreateDesignation_InvalidParent_ReturnsBadRequest()
    {
        var deptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept =
                new Department
                    { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Orphan Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            deptId = dept.Id;
        });

        var request = new CreateDesignationRequest
        {
            Title = "Orphan Role",
            DepartmentId = deptId,
            ParentDesignationId = Guid.NewGuid() // Fake parent
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateDesignationEndpoint, CreateDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid parent designation.");
    }

    [Fact]
    public async Task CreateDesignation_DuplicateNameUnderSameParent_ReturnsConflict()
    {
        var existingTitle = $"Duplicate_{Guid.NewGuid():N}";
        var deptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Dup Dept" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            deptId = dept.Id;

            db.Designations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = existingTitle,
                    ParentDesignationId = null
                });
            await db.SaveChangesAsync();
        });

        var request = new CreateDesignationRequest
        {
            Title = existingTitle,
            DepartmentId = deptId,
            ParentDesignationId = null
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateDesignationEndpoint, CreateDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain(
            "A designation with this title already exists under the selected parent in this department.");
    }

    [Fact]
    public async Task CreateDesignation_ParentFromDifferentDepartment_ReturnsBadRequest()
    {
        var otherDeptId = Guid.NewGuid();
        var localDeptId = Guid.NewGuid();
        var parentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept1 = new Department
            {
                Id = otherDeptId, OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Dept 1"
            };
            var dept2 = new Department
            {
                Id = localDeptId, OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Dept 2"
            };
            await db.Departments.AddRangeAsync(dept1, dept2);

            var parent = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = otherDeptId,
                Title = $"OtherDeptParent_{Guid.NewGuid():N}"
            };
            db.Designations.Add(parent);
            await db.SaveChangesAsync();
            parentId = parent.Id;
        });

        var request = new CreateDesignationRequest
        {
            Title = "Child In Default Dept",
            DepartmentId = localDeptId,
            ParentDesignationId = parentId
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateDesignationEndpoint, CreateDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A designation cannot report to a designation in a different department.");
    }
}