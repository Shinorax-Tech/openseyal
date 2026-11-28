using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class GetAttendancePoliciesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetAttendancePolicies_PaginationFilteringAndProjection_Succeeds()
    {
        var branchName = $"Branch_{Guid.NewGuid():N}";
        var branch = new Branch
            { OrganizationId = DefaultOrganizationId, Name = branchName, Code = Guid.NewGuid().ToString("N")[..10] };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var defaultPolicy = new AttendancePolicy
                { OrganizationId = DefaultOrganizationId, BranchId = null, FullDayHours = 9m, HalfDayHours = 4.5m };
            var branchPolicy = new AttendancePolicy
                { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, FullDayHours = 8m, HalfDayHours = 4m };
            await db.AttendancePolicies.AddRangeAsync(defaultPolicy, branchPolicy);
            await db.SaveChangesAsync();
        });

        var req = new GetAttendancePoliciesRequest { Filter = "BranchId != null" };
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetAttendancePoliciesEndpoint, GetAttendancePoliciesRequest,
                    Paging<AttendancePolicyResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var policy = res.Data.First();
        policy.BranchId.ShouldBe(branch.Id);
        policy.BranchName.ShouldBe(branchName);
        policy.IsDefault.ShouldBeFalse();
        policy.FullDayHours.ShouldBe(8m);
    }

    [Fact]
    public async Task GetAttendancePolicies_IncludeDeleted_RespectsFlag()
    {
        var uniqueHours = 12.34m;

        var deletedPolicy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            FullDayHours = uniqueHours,
            HalfDayHours = 4m,
            DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(deletedPolicy);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetAttendancePoliciesRequest { Filter = $"FullDayHours={uniqueHours}" };
        var (rspActive, resActive) =
            await client
                .GETAsync<GetAttendancePoliciesEndpoint, GetAttendancePoliciesRequest,
                    Paging<AttendancePolicyResponse>>(reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.ShouldBeEmpty();

        // With IncludeDeleted
        var reqDeleted = new GetAttendancePoliciesRequest
            { Filter = $"FullDayHours={uniqueHours}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client
                .GETAsync<GetAttendancePoliciesEndpoint, GetAttendancePoliciesRequest,
                    Paging<AttendancePolicyResponse>>(reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
        resDeleted.Data.First().FullDayHours.ShouldBe(uniqueHours);
    }
}