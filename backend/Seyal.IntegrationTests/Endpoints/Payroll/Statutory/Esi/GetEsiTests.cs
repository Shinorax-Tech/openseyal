using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Statutory.Esi;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.Esi;

public class GetEsiTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetEsi_WhenExists_ReturnsOkAndData()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EsiConfigurations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    RegistrationNumber = "ESI-12345",
                    DeductionCycle = StatutoryDeductionCycle.Monthly,
                    EmployeeContributionRate = 0.75m,
                    IsActive = true
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var (rsp, res) = await client.GETAsync<GetEsiEndpoint, EsiResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.RegistrationNumber.ShouldBe("ESI-12345");
        res.EmployeeContributionRate.ShouldBe(0.75m);
        res.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task GetEsi_WhenNotExists_ReturnsNotFound()
    {
        var client = CreateClient();
        var (rsp, _) = await client.GETAsync<GetEsiEndpoint, EsiResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}