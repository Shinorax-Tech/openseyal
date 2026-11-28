using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class RestoreWorkWeekProfileTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task Restore_ValidRequest_Succeeds()
    {
        var profile = new WorkWeekProfile
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"ToRestore-{Guid.NewGuid():N}",
            DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();
        });

        var request = new RestoreWorkWeekProfileRequest { Id = profile.Id };
        var client = CreateIdempotentClient(profile.xmin.ToString());

        var (rsp, _) = await client
                           .POSTAsync<RestoreWorkWeekProfileEndpoint, RestoreWorkWeekProfileRequest, EmptyResponse>(
                               request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<WorkWeekProfile>(profile.Id);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}