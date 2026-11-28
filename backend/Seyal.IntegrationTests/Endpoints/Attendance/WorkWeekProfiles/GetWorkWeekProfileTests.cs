using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class GetWorkWeekProfileTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetWorkWeekProfile_ValidId_ReturnsProjectedData()
    {
        var profile = new WorkWeekProfile
        {
            OrganizationId = DefaultOrganizationId,
            Name = "Engineering standard schedule",
            Monday = [1, 2, 3, 4, 5],
            Saturday = [],
            Sunday = []
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();
        });

        var request = new GetWorkWeekProfileRequest { Id = profile.Id };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetWorkWeekProfileEndpoint, GetWorkWeekProfileRequest, WorkWeekProfileResponse>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(profile.Id);
        res.Name.ShouldBe("Engineering standard schedule");
        res.Monday.ShouldBe([1, 2, 3, 4, 5]);
        res.Saturday.ShouldBeEmpty();
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetWorkWeekProfile_OutsideBranchScope_ReturnsNotFound()
    {
        var foreignProfile = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = "Foreign standard schedule" };

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            foreignProfile.BranchId = otherBranch.Id;
            db.WorkWeekProfiles.Add(foreignProfile);
            await db.SaveChangesAsync();
        });

        var request = new GetWorkWeekProfileRequest { Id = foreignProfile.Id };
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [DefaultBranchId]) }));
        });

        var (rsp, _) =
            await client.GETAsync<GetWorkWeekProfileEndpoint, GetWorkWeekProfileRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}