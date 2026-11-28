using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Statutory.Epf;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.Epf;

public class GetEpfTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetEpf_WhenExists_ReturnsOkAndData()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EpfConfigurations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    RegistrationNumber = "EPF-12345",
                    DeductionCycle = StatutoryDeductionCycle.Monthly,
                    EpfEmployeeContributionRate = 12.0m,
                    IsActive = true
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var (rsp, res) = await client.GETAsync<GetEpfEndpoint, EpfResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.RegistrationNumber.ShouldBe("EPF-12345");
        res.EpfEmployeeContributionRate.ShouldBe(12.0m);
        res.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task GetEpf_WhenNotExists_ReturnsNotFound()
    {
        var client = CreateClient();
        var (rsp, _) = await client.GETAsync<GetEpfEndpoint, EpfResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}