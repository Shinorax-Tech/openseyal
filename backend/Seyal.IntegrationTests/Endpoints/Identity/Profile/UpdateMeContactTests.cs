using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.Contacts;
using Seyal.Features.Identity.Profile;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Profile;

public class UpdateMeContactTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateMeContact_WithOrganization_CreatesAndUpdatesContact()
    {
        var request = new UpsertMeContactRequest
        {
            Phone = "888-888-8888",
            Email = "me.profile@test.com"
        };

        var client = CreateIdempotentClient();

        // Create Profile
        var (rspCreate, resCreate) =
            await client.PUTAsync<UpdateMeContactEndpoint, UpsertMeContactRequest, ContactDto>(request);

        rspCreate.StatusCode.ShouldBe(HttpStatusCode.Created);
        resCreate.ShouldNotBeNull();
        resCreate.Phone.ShouldBe("888-888-8888");

        // Update Profile
        var updateRequest = new UpsertMeContactRequest
        {
            IfMatch = resCreate.ConcurrencyToken,
            Phone = "999-999-9999",
            Email = "me.profile.updated@test.com"
        };

        var updateClient = CreateIdempotentClient(resCreate.ConcurrencyToken);

        var (rspUpdate, resUpdate) =
            await updateClient.PUTAsync<UpdateMeContactEndpoint, UpsertMeContactRequest, ContactDto>(updateRequest);

        rspUpdate.StatusCode.ShouldBe(HttpStatusCode.OK);
        resUpdate.Phone.ShouldBe("999-999-9999");
    }

    [Fact]
    public async Task UpdateMeContact_WithoutOrganization_ReturnsBadRequest()
    {
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Users.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Id = userId, ClerkId = $"c_{userId:N}",
                    Email = $"loner_{userId:N}@test.com"
                });
            await db.SaveChangesAsync();
        });

        var request = new UpsertMeContactRequest
        {
            Phone = "555-000-0000",
            Email = "loner@test.com"
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", "none");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) = await client.PUTAsync<UpdateMeContactEndpoint, UpsertMeContactRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("You must belong to a organization to set up a contact profile.");
    }
}