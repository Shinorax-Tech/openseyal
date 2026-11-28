using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Designations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Designations;

public class GetDesignationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDesignations_PaginationAndFiltering_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var targetTitle = $"Target_{suffix}";
        var ignoredTitle = $"Ignored_{suffix}";

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranchId = Guid.NewGuid();
            await db.Branches.AddAsync(
                new() { Id = otherBranchId, OrganizationId = DefaultOrganizationId, Name = "Branch 2", Code = "B2" });

            var dept1 = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept1_{suffix}" };
            var dept2 = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = otherBranchId, Name = $"Dept2_{suffix}" };
            await db.Departments.AddRangeAsync(dept1, dept2);
            await db.SaveChangesAsync();

            await db.Designations.AddRangeAsync(
                new Designation
                    { OrganizationId = DefaultOrganizationId, DepartmentId = dept1.Id, Title = targetTitle },
                new Designation
                    { OrganizationId = DefaultOrganizationId, DepartmentId = dept2.Id, Title = targetTitle },
                new Designation
                    { OrganizationId = DefaultOrganizationId, DepartmentId = dept1.Id, Title = ignoredTitle });
            await db.SaveChangesAsync();
        });

        var request = new GetDesignationsRequest
        {
            Page = 1,
            PageSize = 10,
            Filter = $"Title={targetTitle}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetDesignationsEndpoint, GetDesignationsRequest, Paging<DesignationResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.All(d => d.Title == targetTitle).ShouldBeTrue();
    }

    [Fact]
    public async Task GetDesignations_IncludeDeleted_RespectsFlag()
    {
        var title = $"SoftDeleted_{Guid.NewGuid():N}";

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
                OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = title,
                DeletedAt = DateTime.UtcNow
            };
            db.Designations.Add(designation);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted (Should NOT find it)
        var reqWithout = new GetDesignationsRequest { Filter = $"Title={title}", IncludeDeleted = false };
        var (rspWithout, resWithout) =
            await client.GETAsync<GetDesignationsEndpoint, GetDesignationsRequest, Paging<DesignationResponse>>(
                reqWithout);

        rspWithout.StatusCode.ShouldBe(HttpStatusCode.OK);
        resWithout.ShouldNotBeNull();
        resWithout.Data.ShouldBeEmpty();

        // With IncludeDeleted (Should find it)
        var reqWith = new GetDesignationsRequest { Filter = $"Title={title}", IncludeDeleted = true };
        var (rspWith, resWith) =
            await client
                .GETAsync<GetDesignationsEndpoint, GetDesignationsRequest, Paging<DesignationResponse>>(reqWith);

        rspWith.StatusCode.ShouldBe(HttpStatusCode.OK);
        resWith.ShouldNotBeNull();
        resWith.Data.Count().ShouldBe(1);
        resWith.Data.First().Title.ShouldBe(title);
    }
}