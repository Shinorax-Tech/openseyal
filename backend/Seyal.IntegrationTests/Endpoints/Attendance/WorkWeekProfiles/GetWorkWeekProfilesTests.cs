using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class GetWorkWeekProfilesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetWorkWeekProfiles_FiltersAndProjectsCorrectly()
    {
        var uniqueMarker = $"FilterProfile_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            await db.WorkWeekProfiles.AddRangeAsync(
                new WorkWeekProfile
                    { OrganizationId = DefaultOrganizationId, Name = $"{uniqueMarker}_A", Saturday = [1, 3] },
                new WorkWeekProfile
                    { OrganizationId = DefaultOrganizationId, Name = $"{uniqueMarker}_B", Saturday = [] },
                new WorkWeekProfile
                    { OrganizationId = DefaultOrganizationId, Name = "Unrelated_Profile", Saturday = [] });
            await db.SaveChangesAsync();
        });

        var request = new GetWorkWeekProfilesRequest
        {
            Filter = $"Name =* {uniqueMarker}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetWorkWeekProfilesEndpoint, GetWorkWeekProfilesRequest, Paging<WorkWeekProfileResponse>>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);

        var altSaturdays = res.Data.First(p => p.Name == $"{uniqueMarker}_A");
        altSaturdays.Saturday.ShouldBe([1, 3]);
    }

    [Fact]
    public async Task GetWorkWeekProfiles_BranchScope_ExcludesInaccessibleProfiles()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            var foreignProfile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, BranchId = otherBranch.Id, Name = "Secret Spy WorkWeek" };
            db.WorkWeekProfiles.Add(foreignProfile);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [DefaultBranchId]) }));
        });
        var request = new GetWorkWeekProfilesRequest { Filter = "Name =* Secret" };

        var (rsp, res) =
            await client
                .GETAsync<GetWorkWeekProfilesEndpoint, GetWorkWeekProfilesRequest, Paging<WorkWeekProfileResponse>>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldBeEmpty();
    }
}