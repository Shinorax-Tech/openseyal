using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Statutory.TaxDetails;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.TaxDetails;

public class GetTaxDetailsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTaxDetails_WhenExists_ReturnsOkAndData()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.OrganisationTaxDetails.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    PanNumber = "ABCDE1234F",
                    TanNumber = "ABCD12345E",
                    TdsCircle = "Circle 1",
                    TaxPaymentFrequency = StatutoryDeductionCycle.Monthly,
                    DeductorType = TaxDeductorType.Employee
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var (rsp, res) = await client.GETAsync<GetTaxDetailsEndpoint, TaxDetailsResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.PanNumber.ShouldBe("ABCDE1234F");
        res.TanNumber.ShouldBe("ABCD12345E");
        res.TdsCircle.ShouldBe("Circle 1");
    }

    [Fact]
    public async Task GetTaxDetails_WhenNotExists_ReturnsNotFound()
    {
        var client = CreateClient();
        var (rsp, _) = await client.GETAsync<GetTaxDetailsEndpoint, TaxDetailsResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}