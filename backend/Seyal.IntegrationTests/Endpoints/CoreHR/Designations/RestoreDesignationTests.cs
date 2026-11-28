using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Designations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class RestoreDesignationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreDesignation_ValidSoftDeleted_Succeeds()
    {
        var designationId = Guid.Empty;
        uint token = 0;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var designation = new Designation
            {
                OrganizationId = DefaultOrganizationId,
                DepartmentId = dept.Id,
                Title = $"ToRestore_{Guid.NewGuid():N}",
                DeletedAt = DateTime.UtcNow
            };
            db.Designations.Add(designation);
            await db.SaveChangesAsync();
            designationId = designation.Id;
            token = designation.xmin;
        });

        var request = new RestoreDesignationRequest { Id = designationId };
        var client = CreateIdempotentClient(token.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreDesignationEndpoint, RestoreDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<Designation>(designationId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task RestoreDesignation_ParentDeleted_ReturnsConflict()
    {
        var childId = Guid.Empty;
        uint token = 0;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var parent = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Deleted Parent",
                DeletedAt = DateTime.UtcNow
            };
            db.Designations.Add(parent);
            await db.SaveChangesAsync();

            var child = new Designation
            {
                OrganizationId = DefaultOrganizationId,
                DepartmentId = dept.Id,
                Title = "Deleted Child",
                ParentDesignationId = parent.Id,
                DeletedAt = DateTime.UtcNow
            };
            db.Designations.Add(child);
            await db.SaveChangesAsync();
            childId = child.Id;
            token = child.xmin;
        });

        var request = new RestoreDesignationRequest { Id = childId };
        var client = CreateIdempotentClient(token.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreDesignationEndpoint, RestoreDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("its parent is currently deleted.");
    }

    [Fact]
    public async Task RestoreDesignation_DuplicateActiveName_ReturnsConflict()
    {
        var deletedId = Guid.Empty;
        uint token = 0;
        var sharedTitle = $"SharedTitle_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var deletedDesignation = new Designation
            {
                OrganizationId = DefaultOrganizationId,
                DepartmentId = dept.Id,
                Title = sharedTitle,
                DeletedAt = DateTime.UtcNow
            };

            var activeDesignation = new Designation
            {
                OrganizationId = DefaultOrganizationId,
                DepartmentId = dept.Id,
                Title = sharedTitle
            };

            await db.Designations.AddRangeAsync(deletedDesignation, activeDesignation);
            await db.SaveChangesAsync();
            deletedId = deletedDesignation.Id;
            token = deletedDesignation.xmin;
        });

        var request = new RestoreDesignationRequest { Id = deletedId };
        var client = CreateIdempotentClient(token.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreDesignationEndpoint, RestoreDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("another active designation with this title already exists in this department");
    }
}