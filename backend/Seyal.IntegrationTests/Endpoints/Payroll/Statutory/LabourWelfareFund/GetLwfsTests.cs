using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Statutory.LabourWelfareFund;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.LabourWelfareFund;

public class GetLwfsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetLwfs_WithGridifyFilter_ReturnsFilteredResults()
    {
        await ExecuteDbContextAsync(async db =>
        {
            await db.LabourWelfareFundConfigurations.AddRangeAsync(
                new LabourWelfareFundConfiguration
                {
                    OrganizationId = DefaultOrganizationId, State = "Tamil Nadu", StateCode = "TN",
                    Status = ComponentStatus.Active
                },
                new LabourWelfareFundConfiguration
                {
                    OrganizationId = DefaultOrganizationId, State = "Kerala", StateCode = "KL",
                    Status = ComponentStatus.Active
                },
                new LabourWelfareFundConfiguration
                {
                    OrganizationId = DefaultOrganizationId, State = "Goa", StateCode = "GA",
                    Status = ComponentStatus.Inactive
                });
            await db.SaveChangesAsync();
        });

        var req = new GetLwfsRequest { Filter = "status=Active" };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetLwfsEndpoint, GetLwfsRequest, Paging<LwfResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2); // TN and KL
        res.Data.ShouldAllBe(c => c.Status == ComponentStatus.Active);
    }
}