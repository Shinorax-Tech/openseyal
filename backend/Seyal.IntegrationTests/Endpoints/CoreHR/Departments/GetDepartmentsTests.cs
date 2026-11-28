using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Departments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class GetDepartmentsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDepartments_PaginationAndFiltering_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var targetName = $"Target_{suffix}";
        var ignoredName = $"Ignored_{suffix}";

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranchId = Guid.NewGuid();
            await db.Branches.AddAsync(
                new() { Id = otherBranchId, OrganizationId = DefaultOrganizationId, Name = "Branch 2", Code = "B2" });
            await db.Departments.AddRangeAsync(
                new Department
                    { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = targetName },
                new Department { OrganizationId = DefaultOrganizationId, BranchId = otherBranchId, Name = targetName },
                new Department
                    { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = ignoredName });
            await db.SaveChangesAsync();
        });

        var request = new GetDepartmentsRequest
        {
            Page = 1,
            PageSize = 10,
            Filter = $"Name={targetName}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetDepartmentsEndpoint, GetDepartmentsRequest, Paging<DepartmentResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.All(d => d.Name == targetName).ShouldBeTrue();
    }

    [Fact]
    public async Task GetDepartments_IncludeDeleted_RespectsFlag()
    {
        var name = $"SoftDeleted_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = name,
                DeletedAt = DateTime.UtcNow
            };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted (Should NOT find it)
        var reqWithout = new GetDepartmentsRequest { Filter = $"Name={name}", IncludeDeleted = false };
        var (rspWithout, resWithout) =
            await client
                .GETAsync<GetDepartmentsEndpoint, GetDepartmentsRequest, Paging<DepartmentResponse>>(reqWithout);

        rspWithout.StatusCode.ShouldBe(HttpStatusCode.OK);
        resWithout.ShouldNotBeNull();
        resWithout.Data.ShouldBeEmpty();

        // With IncludeDeleted (Should find it)
        var reqWith = new GetDepartmentsRequest { Filter = $"Name={name}", IncludeDeleted = true };
        var (rspWith, resWith) =
            await client.GETAsync<GetDepartmentsEndpoint, GetDepartmentsRequest, Paging<DepartmentResponse>>(reqWith);

        rspWith.StatusCode.ShouldBe(HttpStatusCode.OK);
        resWith.ShouldNotBeNull();
        resWith.Data.Count().ShouldBe(1);
        resWith.Data.First().Name.ShouldBe(name);
    }
}