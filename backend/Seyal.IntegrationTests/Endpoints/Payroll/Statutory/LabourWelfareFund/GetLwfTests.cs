using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Statutory;
using Seyal.Features.Payroll.Statutory.LabourWelfareFund;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.LabourWelfareFund;

public class GetLwfTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetLwf_WhenExists_ReturnsOkAndData()
    {
        var configId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new LabourWelfareFundConfiguration
                { OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL" };
            db.LabourWelfareFundConfigurations.Add(config);
            await db.SaveChangesAsync();
            configId = config.Id;
        });

        var req = new GetLwfRequest { Id = configId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetLwfEndpoint, GetLwfRequest, LwfResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(configId);
        res.State.ShouldBe("Delhi");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task GetLwf_UnknownIdOrOrganization_ReturnsNotFound(bool unknownOrganization)
    {
        var config = new LabourWelfareFundConfiguration
            { OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL" };
        await ExecuteDbContextAsync(async db =>
        {
            db.LabourWelfareFundConfigurations.Add(config);
            await db.SaveChangesAsync();
        });

        var req = new GetLwfRequest { Id = unknownOrganization ? config.Id : Guid.NewGuid() };
        using var client = CreateClient(c =>
        {
            if (unknownOrganization)
                c.DefaultRequestHeaders.Add("X-Test-OrganizationId", Guid.NewGuid().ToString());
        });

        var (rsp, _) = await client.GETAsync<GetLwfEndpoint, GetLwfRequest, LwfResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}