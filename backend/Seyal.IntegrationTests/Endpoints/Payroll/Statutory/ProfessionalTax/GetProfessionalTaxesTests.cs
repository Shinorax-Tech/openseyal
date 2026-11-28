using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Statutory;
using Seyal.Features.Payroll.Statutory.ProfessionalTax;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.ProfessionalTax;

public class GetProfessionalTaxesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetProfessionalTaxes_ReturnsListWithoutSlabs()
    {
        await ExecuteDbContextAsync(async db =>
        {
            await db.ProfessionalTaxConfigurations.AddRangeAsync(
                new ProfessionalTaxConfiguration
                    { OrganizationId = DefaultOrganizationId, State = "Tamil Nadu", StateCode = "TN" },
                new ProfessionalTaxConfiguration
                    { OrganizationId = DefaultOrganizationId, State = "Kerala", StateCode = "KL" });
            await db.SaveChangesAsync();
        });

        var req = new GetProfessionalTaxesRequest();
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetProfessionalTaxesEndpoint, GetProfessionalTaxesRequest,
                    Paging<ProfessionalTaxResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);

        // Endpoint explicitly drops Slabs from list results to avoid N+1 inflation
        res.Data.ShouldAllBe(pt => pt.Slabs.Count == 0);
    }
}