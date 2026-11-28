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

public class UpdateOrganizationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateOrganization_ValidRequest_UpdatesSuccessfully()
    {
        var ifMatch = await GetConcurrencyTokenAsync<Organization>(DefaultOrganizationId);

        var request = new UpdateOrganizationRequest
        {
            Id = DefaultOrganizationId,
            OrganizationName = "Updated Patch Corp",
            LegalName = "Updated Patch Corp Legal Name",
            RegistrationNumber = "REG-98765",
            EmailDomain = "updated.com",
            Type = BusinessEntityType.PrivateLimited,
            IndustryType = "Healthcare",
            Website = "https://updated.com"
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", ifMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, res) =
            await client.PATCHAsync<UpdateOrganizationEndpoint, UpdateOrganizationRequest, OrganizationResponse>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Name.ShouldBe("Updated Patch Corp");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.Trim('"').ShouldBe(res.ConcurrencyToken);

        var updated =
            await ExecuteDbContextAsync(async db
                => await db.Organizations.AsNoTracking().FirstAsync(c => c.Id == DefaultOrganizationId));

        updated.Name.ShouldBe("Updated Patch Corp");
        updated.IndustryType.ShouldBe("Healthcare");
        updated.Website.ShouldBe("https://updated.com");
        updated.LegalName.ShouldBe("Updated Patch Corp Legal Name");
        updated.RegistrationNumber.ShouldBe("REG-98765");
        updated.EmailDomain.ShouldBe("updated.com");
    }

    [Fact]
    public async Task UpdateOrganization_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        var request = new UpdateOrganizationRequest
        {
            Id = DefaultOrganizationId,
            OrganizationName = "Conflict Corp"
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", "\"999999\"");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) =
            await client.PATCHAsync<UpdateOrganizationEndpoint, UpdateOrganizationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateOrganization_WrongOrganizationId_ReturnsForbidden()
    {
        var otherOrganizationId = Guid.NewGuid();

        var request = new UpdateOrganizationRequest
        {
            Id = otherOrganizationId,
            OrganizationName = "Hack Attempt Corp"
        };

        var client = CreateIdempotentClient("\"12345\"");

        var (rsp, _) =
            await client.PATCHAsync<UpdateOrganizationEndpoint, UpdateOrganizationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UpdateOrganization_InvalidPanNumber_ReturnsBadRequest()
    {
        var ifMatch = await GetConcurrencyTokenAsync<Organization>(DefaultOrganizationId);

        var request = new UpdateOrganizationRequest
        {
            Id = DefaultOrganizationId,
            OrganizationName = "Updated Patch Corp",
            PanNumber = "INVALID_PAN"
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", ifMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) =
            await client.PATCHAsync<UpdateOrganizationEndpoint, UpdateOrganizationRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid PAN number format.");
    }
}