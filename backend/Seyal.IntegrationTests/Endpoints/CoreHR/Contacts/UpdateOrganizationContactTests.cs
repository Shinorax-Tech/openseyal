using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.CoreHR.Contacts;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Contacts;

public class UpdateOrganizationContactTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateOrganizationContact_OwnOrganization_CreatesAndUpdatesContact()
    {
        var request = new UpsertContactRequest
        {
            Id = DefaultOrganizationId,
            Phone = "123-456-7890",
            AlternatePhone = "098-765-4321",
            Email = "contact@ownorganization.com"
        };

        var client = CreateIdempotentClient();

        // Create (PUT when null -> returns 201 Created)
        var (rspCreate, resCreate) =
            await client.PUTAsync<UpdateOrganizationContactEndpoint, UpsertContactRequest, ContactDto>(request);

        rspCreate.StatusCode.ShouldBe(HttpStatusCode.Created);
        resCreate.ShouldNotBeNull();
        resCreate.Phone.ShouldBe("123-456-7890");
        resCreate.Email.ShouldBe("contact@ownorganization.com");
        resCreate.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        // Update (PUT when exists -> returns 200 OK with If-Match)
        var updateRequest = new UpsertContactRequest
        {
            Id = DefaultOrganizationId,
            IfMatch = resCreate.ConcurrencyToken,
            Phone = "555-555-5555",
            Email = "new_contact@ownorganization.com"
        };

        var updateClient = CreateIdempotentClient(resCreate.ConcurrencyToken);

        var (rspUpdate, resUpdate) =
            await updateClient.PUTAsync<UpdateOrganizationContactEndpoint, UpsertContactRequest, ContactDto>(
                updateRequest);

        rspUpdate.StatusCode.ShouldBe(HttpStatusCode.OK);
        resUpdate.Phone.ShouldBe("555-555-5555");
        resUpdate.Email.ShouldBe("new_contact@ownorganization.com");

        var dbContact = await ExecuteDbContextAsync(async db =>
                            await db.Contacts.AsNoTracking()
                                    .FirstOrDefaultAsync(c => c.TargetOrganizationId == DefaultOrganizationId));
        dbContact.ShouldNotBeNull();
        dbContact.Phone.ShouldBe("555-555-5555");
    }

    [Fact]
    public async Task UpdateOrganizationContact_OtherOrganization_ReturnsForbidden()
    {
        var otherOrganizationId = Guid.NewGuid();

        var request = new UpsertContactRequest
        {
            Id = otherOrganizationId,
            Phone = "111-222-3333",
            Email = "intruder@other.com"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.PUTAsync<UpdateOrganizationContactEndpoint, UpsertContactRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}