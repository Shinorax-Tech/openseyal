using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.CoreHR.Addresses;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Addresses;

public class UpdateOrganizationAddressTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateOrganizationAddress_OwnOrganization_Succeeds()
    {
        var request = new UpsertAddressRequest
        {
            Id = DefaultOrganizationId,
            AddressLine = "500 Main Office Road",
            City = "HQ Center",
            Country = "USA"
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateOrganizationAddressEndpoint, UpsertAddressRequest, AddressDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.AddressLine.ShouldBe("500 Main Office Road");

        var savedAddress = await ExecuteDbContextAsync(async db =>
                               await db.Addresses.AsNoTracking()
                                       .FirstOrDefaultAsync(a => a.OrganizationId == DefaultOrganizationId));
        savedAddress.ShouldNotBeNull();
        savedAddress.AddressLine.ShouldBe("500 Main Office Road");
    }

    [Fact]
    public async Task UpdateOrganizationAddress_OtherOrganization_ReturnsForbidden()
    {
        var otherOrganizationId = Guid.NewGuid();

        var request = new UpsertAddressRequest
        {
            Id = otherOrganizationId,
            AddressLine = "Intruder Office"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.PUTAsync<UpdateOrganizationAddressEndpoint, UpsertAddressRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}