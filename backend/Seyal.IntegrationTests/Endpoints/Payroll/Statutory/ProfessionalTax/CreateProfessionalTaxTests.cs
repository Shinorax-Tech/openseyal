using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Statutory.ProfessionalTax;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.ProfessionalTax;

public class CreateProfessionalTaxTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateProfessionalTax_WhenValidPayload_ReturnsCreatedAndSavesSlabs()
    {
        var req = new CreateProfessionalTaxRequest
        {
            State = "Karnataka",
            StateCode = "KA",
            LocationName = "Bangalore",
            TaxConfigurationFrequency = StatutoryDeductionCycle.Monthly,
            GrossSalaryConfigurationFrequency = StatutoryDeductionCycle.Monthly,
            IsProfessionalTaxSupported = true,
            Slabs =
            [
                new() { StartAmount = 0m, EndAmount = 14999m, PayAmount = 0m },
                new() { StartAmount = 15000m, EndAmount = 999999m, PayAmount = 200m }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<CreateProfessionalTaxEndpoint, CreateProfessionalTaxRequest, ProfessionalTaxResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.State.ShouldBe("Karnataka");
        res.Slabs.Count.ShouldBe(2);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
        rsp.Headers.Location.ShouldNotBeNull();

        var inDb = await ExecuteDbContextAsync(db => db.ProfessionalTaxConfigurations
                                                       .Include(pt => pt.Slabs)
                                                       .FirstOrDefaultAsync(pt => pt.Id == res.Id));

        inDb.ShouldNotBeNull();
        inDb.State.ShouldBe("Karnataka");
        inDb.Slabs.Count.ShouldBe(2);
    }

    [Fact]
    public async Task CreateProfessionalTax_WhenStateAlreadyExists_ReturnsConflict()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.ProfessionalTaxConfigurations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    State = "Tamil Nadu",
                    StateCode = "TN"
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateProfessionalTaxRequest
        {
            State = "Tamil Nadu", // Duplicate state
            StateCode = "TN"
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateProfessionalTaxEndpoint, CreateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }

    [Fact]
    public async Task CreateProfessionalTax_WhenInvalidSlabRange_ReturnsBadRequest()
    {
        var req = new CreateProfessionalTaxRequest
        {
            State = "Goa",
            StateCode = "GA",
            Slabs =
            [
                new() { StartAmount = 1000m, EndAmount = 500m, PayAmount = 0m } // EndAmount < StartAmount
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateProfessionalTaxEndpoint, CreateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("greater than or equal to StartAmount");
    }
}