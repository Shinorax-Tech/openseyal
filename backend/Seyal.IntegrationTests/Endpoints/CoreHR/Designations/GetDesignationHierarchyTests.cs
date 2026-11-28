using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Designations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class GetDesignationHierarchyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDesignationHierarchy_ReturnsNestedStructure()
    {
        var rootId = Guid.Empty;
        var childId = Guid.Empty;
        var grandchildId = Guid.Empty;
        var deptId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"TreeDept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var root = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Root_{Guid.NewGuid():N}" };
            db.Designations.Add(root);
            await db.SaveChangesAsync();

            var child = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Child_{Guid.NewGuid():N}",
                ParentDesignationId = root.Id
            };
            db.Designations.Add(child);
            await db.SaveChangesAsync();

            var grandchild = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id,
                Title = $"Grandchild_{Guid.NewGuid():N}",
                ParentDesignationId = child.Id
            };
            db.Designations.Add(grandchild);
            await db.SaveChangesAsync();

            rootId = root.Id;
            childId = child.Id;
            grandchildId = grandchild.Id;
            deptId = dept.Id;
        });

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetDesignationHierarchyEndpoint, GetDesignationHierarchyRequest, List<DesignationResponse>>(
                    new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.SelectMany(d => d.SubDesignations.Prepend(d))
           .ShouldAllBe(d => !string.IsNullOrWhiteSpace(d.ConcurrencyToken));
        res.ShouldNotBeNull();

        // Ensure Root exists and check nesting
        var parsedRoot = res.FirstOrDefault(d => d.Id == rootId);
        parsedRoot.ShouldNotBeNull();
        parsedRoot.Level.ShouldBe(0);
        parsedRoot.DepartmentId.ShouldBe(deptId);
        parsedRoot.BranchId.ShouldBe(DefaultBranchId);
        parsedRoot.SubDesignations.Count.ShouldBe(1);

        var parsedChild = parsedRoot.SubDesignations.First();
        parsedChild.Id.ShouldBe(childId);
        parsedChild.Level.ShouldBe(1);
        parsedChild.DepartmentId.ShouldBe(deptId);
        parsedChild.BranchId.ShouldBe(DefaultBranchId);
        parsedChild.SubDesignations.Count.ShouldBe(1);

        var parsedGrandchild = parsedChild.SubDesignations.First();
        parsedGrandchild.Id.ShouldBe(grandchildId);
        parsedGrandchild.Level.ShouldBe(2);
        parsedGrandchild.DepartmentId.ShouldBe(deptId);
        parsedGrandchild.BranchId.ShouldBe(DefaultBranchId);
        parsedGrandchild.SubDesignations.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetDesignationHierarchy_ExcludesSoftDeletedNodes()
    {
        var rootId = Guid.Empty;
        var deletedChildId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                Name = $"TreeDept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var root = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Root_{Guid.NewGuid():N}" };
            db.Designations.Add(root);
            await db.SaveChangesAsync();

            var deletedChild = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = "Deleted Child",
                ParentDesignationId = root.Id,
                DeletedAt = DateTime.UtcNow
            };
            db.Designations.Add(deletedChild);
            await db.SaveChangesAsync();

            rootId = root.Id;
            deletedChildId = deletedChild.Id;
        });

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetDesignationHierarchyEndpoint, GetDesignationHierarchyRequest, List<DesignationResponse>>(
                    new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.SelectMany(d => d.SubDesignations.Prepend(d))
           .ShouldAllBe(d => !string.IsNullOrWhiteSpace(d.ConcurrencyToken));
        res.ShouldNotBeNull();

        var parsedRoot = res.FirstOrDefault(d => d.Id == rootId);
        parsedRoot.ShouldNotBeNull();

        // Ensure the deleted child does not appear in the hierarchy
        parsedRoot.SubDesignations.Any(sub => sub.Id == deletedChildId).ShouldBeFalse();
    }

    [Fact]
    public async Task GetDesignationHierarchy_FilterByBranchId_ReturnsOnlyBranchNodes()
    {
        var otherBranchId = Guid.NewGuid();
        var defaultRootId = Guid.Empty;
        var otherRootId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new() { Id = otherBranchId, OrganizationId = DefaultOrganizationId, Name = "Branch 2", Code = "B2" });

            var dept1 = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "HQ Dept" };
            var dept2 = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = otherBranchId, Name = "B2 Dept" };
            db.Departments.AddRange(dept1, dept2);
            await db.SaveChangesAsync();

            var defaultRoot = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept1.Id, Title = "HQ Root" };
            var otherRoot = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept2.Id, Title = "B2 Root" };
            db.Designations.AddRange(defaultRoot, otherRoot);
            await db.SaveChangesAsync();

            defaultRootId = defaultRoot.Id;
            otherRootId = otherRoot.Id;
        });

        var client = CreateClient();
        var request = new GetDesignationHierarchyRequest { BranchId = DefaultBranchId };
        var (rsp, res) =
            await client
                .GETAsync<GetDesignationHierarchyEndpoint, GetDesignationHierarchyRequest, List<DesignationResponse>>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Any(d => d.Id == defaultRootId).ShouldBeTrue();
        res.Any(d => d.Id == otherRootId).ShouldBeFalse();
    }
}