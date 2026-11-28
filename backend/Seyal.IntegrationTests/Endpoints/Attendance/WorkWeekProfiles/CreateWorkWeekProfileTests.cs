using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class CreateWorkWeekProfileTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateWorkWeekProfile_ValidRequest_Succeeds()
    {
        var request = new CreateWorkWeekProfileRequest
        {
            Name = "Standard Alternate Saturdays",
            Description = "Working Monday to Friday, and 2nd and 4th Saturdays",
            Monday = [1, 2, 3, 4, 5],
            Tuesday = [1, 2, 3, 4, 5],
            Wednesday = [1, 2, 3, 4, 5],
            Thursday = [1, 2, 3, 4, 5],
            Friday = [1, 2, 3, 4, 5],
            Saturday = [2, 4], // Alternate
            Sunday = []        // All off
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateWorkWeekProfileEndpoint, CreateWorkWeekProfileRequest, WorkWeekProfileResponse>(
                    request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetWorkWeekProfileEndpoint, GetWorkWeekProfileRequest, WorkWeekProfileResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.Name.ShouldBe(request.Name);
        res.Monday.ShouldBe(request.Monday.Order().ToArray());

        var profile = await FindEntityAsync<WorkWeekProfile>(res.Id);
        profile.ShouldNotBeNull();
        profile.Name.ShouldBe("Standard Alternate Saturdays");
        profile.Saturday.ShouldBe([2, 4]);
        profile.Sunday.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateWorkWeekProfile_DuplicateName_ReturnsConflict()
    {
        var existingName = "Clashing Profile Name";

        await ExecuteDbContextAsync(async db =>
        {
            var exists = await db.WorkWeekProfiles.AnyAsync(w => w.Name == existingName);

            if (!exists)
            {
                db.WorkWeekProfiles.Add(new() { OrganizationId = DefaultOrganizationId, Name = existingName });
                await db.SaveChangesAsync();
            }
        });

        var request = new CreateWorkWeekProfileRequest { Name = existingName };
        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateWorkWeekProfileEndpoint, CreateWorkWeekProfileRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A work week profile with this name already exists.");
    }

    [Fact]
    public async Task CreateWorkWeekProfile_InvalidOccurrences_ReturnsBadRequest()
    {
        var request = new CreateWorkWeekProfileRequest
        {
            Name = "Invalid Arrays Profile",
            Saturday = [1, 2, 2], // Fails unique constraint
            Sunday = [0, 6]       // Fails range constraints
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateWorkWeekProfileEndpoint, CreateWorkWeekProfileRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}