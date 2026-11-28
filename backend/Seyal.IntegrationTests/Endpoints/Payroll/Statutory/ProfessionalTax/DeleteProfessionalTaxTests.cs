using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Statutory;
using Seyal.Features.Payroll.Statutory.ProfessionalTax;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.ProfessionalTax;

public class DeleteProfessionalTaxTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteProfessionalTax_WhenExists_DeletesSuccessfully()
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

        var req = new DeleteProfessionalTaxRequest { Id = configId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<ProfessionalTaxConfiguration>(configId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteProfessionalTaxEndpoint, DeleteProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await ExecuteDbContextAsync(db => db.ProfessionalTaxConfigurations
                                                          .IgnoreQueryFilters()
                                                          .FirstOrDefaultAsync(pt => pt.Id == configId));

        deleted.ShouldNotBeNull();
        deleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteProfessionalTax_WhenNotExists_ReturnsNotFound()
    {
        var req = new DeleteProfessionalTaxRequest { Id = Guid.NewGuid() };
        var client = CreateIdempotentClient("0");

        var (rsp, _) =
            await client.DELETEAsync<DeleteProfessionalTaxEndpoint, DeleteProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}