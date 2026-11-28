using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Statutory;
using Seyal.Features.Payroll.Statutory.ProfessionalTax;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.ProfessionalTax;

public class GetProfessionalTaxTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetProfessionalTax_WhenExists_ReturnsOkAndDataWithSlabs()
    {
        var configId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new ProfessionalTaxConfiguration
            {
                OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL",
                Slabs = [new() { StartAmount = 0, EndAmount = 1000, PayAmount = 0 }]
            };
            db.ProfessionalTaxConfigurations.Add(config);
            await db.SaveChangesAsync();
            configId = config.Id;
        });

        var req = new GetProfessionalTaxRequest { Id = configId };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetProfessionalTaxEndpoint, GetProfessionalTaxRequest, ProfessionalTaxResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(configId);
        res.State.ShouldBe("Delhi");
        res.Slabs.Count.ShouldBe(1);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task GetProfessionalTax_UnknownIdOrOrganization_ReturnsNotFound(bool unknownOrganization)
    {
        var config = new ProfessionalTaxConfiguration
            { OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL" };
        await ExecuteDbContextAsync(async db =>
        {
            db.ProfessionalTaxConfigurations.Add(config);
            await db.SaveChangesAsync();
        });

        var req = new GetProfessionalTaxRequest { Id = unknownOrganization ? config.Id : Guid.NewGuid() };
        using var client = CreateClient(c =>
        {
            if (unknownOrganization)
                c.DefaultRequestHeaders.Add("X-Test-OrganizationId", Guid.NewGuid().ToString());
        });

        var (rsp, _) =
            await client.GETAsync<GetProfessionalTaxEndpoint, GetProfessionalTaxRequest, ProfessionalTaxResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}