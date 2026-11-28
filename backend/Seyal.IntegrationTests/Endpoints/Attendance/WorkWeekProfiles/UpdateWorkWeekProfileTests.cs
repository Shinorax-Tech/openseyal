using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class UpdateWorkWeekProfileTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateWorkWeekProfile_ValidRequest_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var profile = new WorkWeekProfile
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"Old Name {suffix}",
            Monday = [1, 2, 3, 4, 5],
            Saturday = []
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();

            var freshProfile = await db.WorkWeekProfiles.AsNoTracking().FirstAsync(w => w.Id == profile.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshProfile.xmin);
        });

        var request = new UpdateWorkWeekProfileRequest
        {
            Id = profile.Id,
            IfMatch = ifMatch,
            Name = $"New Name {suffix}",
            Description = "Updated description",
            Monday = [1, 2, 3, 4, 5],
            Saturday = [1, 3] // Changed Saturday occurrences
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, response) =
            await client
                .PATCHAsync<UpdateWorkWeekProfileEndpoint, UpdateWorkWeekProfileRequest, WorkWeekProfileResponse>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updated = await FindEntityAsync<WorkWeekProfile>(profile.Id);
        updated.ShouldNotBeNull();
        updated.Name.ShouldBe($"New Name {suffix}");
        updated.Description.ShouldBe("Updated description");
        updated.Saturday.ShouldBe([1, 3]);
    }

    [Fact]
    public async Task UpdateWorkWeekProfile_DuplicateName_ReturnsConflict()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var existingProfile = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = $"Taken-{suffix}" };
        var targetProfile = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = $"Target-{suffix}" };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            await db.WorkWeekProfiles.AddRangeAsync(existingProfile, targetProfile);
            await db.SaveChangesAsync();

            var freshTarget = await db.WorkWeekProfiles.AsNoTracking().FirstAsync(w => w.Id == targetProfile.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTarget.xmin);
        });

        var request = new UpdateWorkWeekProfileRequest
        {
            Id = targetProfile.Id,
            IfMatch = ifMatch,
            Name = $"Taken-{suffix}" // Stealing the existing name
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateWorkWeekProfileEndpoint, UpdateWorkWeekProfileRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Another work week profile with this name already exists.");
    }

    [Fact]
    public async Task UpdateWorkWeekProfile_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var profile = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = $"ConcurrencyTest-{Guid.NewGuid():N}" };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpdateWorkWeekProfileRequest
        {
            Id = profile.Id,
            IfMatch = invalidIfMatch,
            Name = "New Concurrency Name"
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateWorkWeekProfileEndpoint, UpdateWorkWeekProfileRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}