using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Statutory.TaxDetails;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.TaxDetails;

public class UpsertTaxDetailsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpsertTaxDetails_WhenNotExists_CreatesNewConfiguration()
    {
        var req = new UpsertTaxDetailsRequest
        {
            PanNumber = "ABCDE1234F",
            TanNumber = "ABCD12345E",
            TdsCircle = "Circle 1",
            TaxPaymentFrequency = StatutoryDeductionCycle.Monthly,
            DeductorType = TaxDeductorType.NonEmployee,
            AuthorizedPersonName = "John Doe"
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client.PUTAsync<UpsertTaxDetailsEndpoint, UpsertTaxDetailsRequest, TaxDetailsResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.PanNumber.ShouldBe("ABCDE1234F");
        res.DeductorType.ShouldBe(TaxDeductorType.NonEmployee);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        var inDb = await ExecuteDbContextAsync(db =>
                       db.OrganisationTaxDetails.FirstOrDefaultAsync(d => d.OrganizationId == DefaultOrganizationId));
        inDb.ShouldNotBeNull();
        inDb.PanNumber.ShouldBe("ABCDE1234F");
    }

    [Fact]
    public async Task UpsertTaxDetails_WhenExists_UpdatesSuccessfully()
    {
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new OrganisationTaxDetail { OrganizationId = DefaultOrganizationId, PanNumber = "ABCDE1234F" };
            db.OrganisationTaxDetails.Add(config);
            await db.SaveChangesAsync();
            token = ConcurrencyTokenHelper.ToHeader(config.xmin);
        });

        var req = new UpsertTaxDetailsRequest
        {
            IfMatch = token,
            PanNumber = "ZYXWV9876U",
            TanNumber = "ABCD12345E"
        };

        var client = CreateIdempotentClient(token);
        var (rsp, res) =
            await client.PUTAsync<UpsertTaxDetailsEndpoint, UpsertTaxDetailsRequest, TaxDetailsResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.PanNumber.ShouldBe("ZYXWV9876U");

        var inDb = await ExecuteDbContextAsync(db =>
                       db.OrganisationTaxDetails.FirstOrDefaultAsync(d => d.OrganizationId == DefaultOrganizationId));
        inDb!.PanNumber.ShouldBe("ZYXWV9876U");
    }

    [Fact]
    public async Task UpsertTaxDetails_WhenExistsAndNoIfMatch_ReturnsBadRequest()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.OrganisationTaxDetails.Add(new() { OrganizationId = DefaultOrganizationId, PanNumber = "ABCDE1234F" });
            await db.SaveChangesAsync();
        });

        var req = new UpsertTaxDetailsRequest { PanNumber = "ZYXWV9876U" };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.PUTAsync<UpsertTaxDetailsEndpoint, UpsertTaxDetailsRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid or missing If-Match header.");
    }

    [Fact]
    public async Task UpsertTaxDetails_WhenConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.OrganisationTaxDetails.Add(new() { OrganizationId = DefaultOrganizationId, PanNumber = "ABCDE1234F" });
            await db.SaveChangesAsync();
        });

        var invalidToken = "\"9999999\"";
        var req = new UpsertTaxDetailsRequest { IfMatch = invalidToken, PanNumber = "ZYXWV9876U" };

        var client = CreateIdempotentClient(invalidToken);
        var (rsp, _) = await client.PUTAsync<UpsertTaxDetailsEndpoint, UpsertTaxDetailsRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpsertTaxDetails_WithInvalidPanFormat_ReturnsBadRequest()
    {
        var req = new UpsertTaxDetailsRequest
        {
            PanNumber = "INVALID123", // Does not match ^[A-Z]{5}[0-9]{4}[A-Z]$
            TanNumber = "ABCD12345E"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.PUTAsync<UpsertTaxDetailsEndpoint, UpsertTaxDetailsRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid PAN format");
    }
}