using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Organizations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Organizations;

public class GetOrganizationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetOrganization_OwnOrganization_ReturnsOk_WithRelations()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var organization = await db.Organizations.FirstAsync(c => c.Id == DefaultOrganizationId);
            organization.Name = "Full Organization";
            organization.LegalName = "Full Organization Legal Private Limited";
            organization.RegistrationNumber = "CIN-12345";
            organization.EmailDomain = "full.com";

            var address = new Address
                { OrganizationId = DefaultOrganizationId, AddressLine = "456 Corp Blvd", City = "Business City" };
            var contact = new Contact
            {
                OrganizationId = DefaultOrganizationId, TargetOrganizationId = DefaultOrganizationId,
                Email = "info@full.com",
                Phone = "999-888-7777"
            };
            var image = new ProfileImage
            {
                OrganizationId = DefaultOrganizationId, Type = ImageType.Organization,
                ObjectKey = "public/organizations/logo.png"
            };

            db.Addresses.Add(address);
            db.Contacts.Add(contact);
            db.ProfileImages.Add(image);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var request = new GetOrganizationRequest { Id = DefaultOrganizationId };
        var (rsp, res) =
            await client.GETAsync<GetOrganizationEndpoint, GetOrganizationRequest, OrganizationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(DefaultOrganizationId);
        res.Name.ShouldBe("Full Organization");
        res.LegalName.ShouldBe("Full Organization Legal Private Limited");
        res.RegistrationNumber.ShouldBe("CIN-12345");
        res.EmailDomain.ShouldBe("full.com");

        res.Address.ShouldNotBeNull();
        res.Address.AddressLine.ShouldBe("456 Corp Blvd");

        res.Contact.ShouldNotBeNull();
        res.Contact.Email.ShouldBe("info@full.com");

        res.ProfileImageUrl.ShouldEndWith("public/organizations/logo.png");
    }

    [Fact]
    public async Task GetOrganization_OtherOrganization_ReturnsForbidden()
    {
        var otherOrganizationId = Guid.NewGuid();

        var request = new GetOrganizationRequest { Id = otherOrganizationId };
        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<GetOrganizationEndpoint, GetOrganizationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}