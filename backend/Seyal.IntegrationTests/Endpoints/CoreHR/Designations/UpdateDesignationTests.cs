using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Designations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class UpdateDesignationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateDesignation_ValidRequest_Succeeds()
    {
        var parentId = Guid.Empty;
        var targetId = Guid.Empty;
        var deptId = Guid.Empty;
        var ifMatch = string.Empty;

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
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"NewParent_{Guid.NewGuid():N}"
            };
            var target = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Old Title" };
            await db.Designations.AddRangeAsync(parent, target);
            await db.SaveChangesAsync();

            var freshTarget = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == target.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTarget.xmin);
            parentId = parent.Id;
            targetId = target.Id;
            deptId = dept.Id;
        });

        var request = new UpdateDesignationRequest
        {
            Id = targetId,
            Title = "New Title",
            ParentDesignationId = parentId
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PATCHAsync<UpdateDesignationEndpoint, UpdateDesignationRequest, DesignationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Title.ShouldBe(request.Title);
        res.DepartmentId.ShouldBe(deptId);
        res.BranchId.ShouldBe(DefaultBranchId);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updated = await ExecuteDbContextAsync(async db =>
                          await db.Designations.AsNoTracking().FirstAsync(d => d.Id == targetId));
        updated.Title.ShouldBe("New Title");
        updated.ParentDesignationId.ShouldBe(parentId);
    }

    [Fact]
    public async Task UpdateDesignation_SelfParenting_ReturnsBadRequest()
    {
        var targetId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var target = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Self Parent Test" };
            db.Designations.Add(target);
            await db.SaveChangesAsync();

            var freshTarget = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == target.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTarget.xmin);
            targetId = target.Id;
        });

        var request = new UpdateDesignationRequest
        {
            Id = targetId,
            Title = "Self Parent Test",
            ParentDesignationId = targetId // Invalid
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateDesignationEndpoint, UpdateDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A designation cannot be its own parent.");
    }

    [Fact]
    public async Task UpdateDesignation_CircularDependency_ReturnsConflict()
    {
        var aId = Guid.Empty;
        var cId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            // Setup A -> B -> C
            var a = new Designation { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "A" };
            db.Designations.Add(a);
            await db.SaveChangesAsync();

            var b = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "B", ParentDesignationId = a.Id
            };
            db.Designations.Add(b);
            await db.SaveChangesAsync();

            var c = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "C", ParentDesignationId = b.Id
            };
            db.Designations.Add(c);
            await db.SaveChangesAsync();

            var freshA = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == a.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshA.xmin);
            aId = a.Id;
            cId = c.Id;
        });

        // Attempting to make C the parent of A
        var request = new UpdateDesignationRequest
        {
            Id = aId,
            Title = "A",
            ParentDesignationId = cId
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateDesignationEndpoint, UpdateDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Circular dependency detected.");
    }

    [Fact]
    public async Task UpdateDesignation_DuplicateName_ReturnsConflict()
    {
        var parentId = Guid.Empty;
        var targetId = Guid.Empty;
        var ifMatch = string.Empty;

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
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id,
                Title = $"SharedParent_{Guid.NewGuid():N}"
            };
            db.Designations.Add(parent);
            await db.SaveChangesAsync();

            var existing = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Taken Title",
                ParentDesignationId = parent.Id
            };
            var target = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Safe Title",
                ParentDesignationId = parent.Id
            };
            await db.Designations.AddRangeAsync(existing, target);
            await db.SaveChangesAsync();

            var freshTarget = await db.Designations.AsNoTracking().FirstAsync(d => d.Id == target.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTarget.xmin);
            parentId = parent.Id;
            targetId = target.Id;
        });

        var request = new UpdateDesignationRequest
        {
            Id = targetId,
            Title = "Taken Title", // Renaming to an existing sibling's title
            ParentDesignationId = parentId
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateDesignationEndpoint, UpdateDesignationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain(
            "A designation with this title already exists under the selected parent in this department.");
    }
}