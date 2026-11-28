using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Statutory;
using Seyal.Features.Payroll.Statutory.LabourWelfareFund;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.LabourWelfareFund;

public class DeleteLwfTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteLwf_WhenExists_DeletesSuccessfully()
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

        var req = new DeleteLwfRequest { Id = configId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<LabourWelfareFundConfiguration>(configId));

        var (rsp, _) = await client.DELETEAsync<DeleteLwfEndpoint, DeleteLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await FindEntityAsync<LabourWelfareFundConfiguration>(configId);
        deleted.ShouldBeNull(); // Ensure it is no longer returned
    }

    [Fact]
    public async Task DeleteLwf_WhenNotExists_ReturnsNotFound()
    {
        var req = new DeleteLwfRequest { Id = Guid.NewGuid() };
        var client = CreateIdempotentClient("0");

        var (rsp, _) = await client.DELETEAsync<DeleteLwfEndpoint, DeleteLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}