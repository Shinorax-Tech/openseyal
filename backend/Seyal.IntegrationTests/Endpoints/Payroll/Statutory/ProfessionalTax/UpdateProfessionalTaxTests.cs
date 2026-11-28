using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Statutory;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Statutory.ProfessionalTax;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.ProfessionalTax;

public class UpdateProfessionalTaxTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateProfessionalTax_WhenValidPayload_WipesAndReplacesSlabsSuccessfully()
    {
        var configId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new ProfessionalTaxConfiguration
            {
                OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL",
                Slabs =
                [
                    new() { StartAmount = 0, EndAmount = 1000, PayAmount = 0 },
                    new() { StartAmount = 1001, EndAmount = 2000, PayAmount = 50 }
                ]
            };
            db.ProfessionalTaxConfigurations.Add(config);
            await db.SaveChangesAsync();
            configId = config.Id;
        });

        // Fetch a fresh token to ensure no in-memory staleness from the entity tracker
        var token = await ExecuteDbContextAsync(async db =>
        {
            var c = await db.ProfessionalTaxConfigurations.FirstAsync(x => x.Id == configId);

            return ConcurrencyTokenHelper.ToHeader(c.xmin);
        });

        var req = new UpdateProfessionalTaxRequest
        {
            Id = configId,
            IfMatch = token,
            State = "New Delhi", // Updated state
            StateCode = "DL",
            Slabs =
            [
                new() { StartAmount = 0, EndAmount = 5000, PayAmount = 100 } // Single completely different slab
            ]
        };

        var client = CreateIdempotentClient(token);
        var (rsp, _) =
            await client.PUTAsync<UpdateProfessionalTaxEndpoint, UpdateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var inDb = await ExecuteDbContextAsync(db => db.ProfessionalTaxConfigurations
                                                       .Include(pt => pt.Slabs)
                                                       .FirstOrDefaultAsync(pt => pt.Id == configId));

        inDb.ShouldNotBeNull();
        inDb.State.ShouldBe("New Delhi");
        inDb.Slabs.Count.ShouldBe(1);
        inDb.Slabs.First().PayAmount.ShouldBe(100m);
    }

    [Fact]
    public async Task UpdateProfessionalTax_WhenStateChangedToExisting_ReturnsConflict()
    {
        var configId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var configToUpdate = new ProfessionalTaxConfiguration
                { OrganizationId = DefaultOrganizationId, State = "Tamil Nadu", StateCode = "TN" };
            var existingConfig = new ProfessionalTaxConfiguration
                { OrganizationId = DefaultOrganizationId, State = "Kerala", StateCode = "KL" };

            await db.ProfessionalTaxConfigurations.AddRangeAsync(configToUpdate, existingConfig);
            await db.SaveChangesAsync();

            configId = configToUpdate.Id;
        });

        var token = await ExecuteDbContextAsync(async db =>
        {
            var c = await db.ProfessionalTaxConfigurations.FirstAsync(x => x.Id == configId);

            return ConcurrencyTokenHelper.ToHeader(c.xmin);
        });

        var req = new UpdateProfessionalTaxRequest
            { Id = configId, IfMatch = token, State = "Kerala", StateCode = "KL" };

        var client = CreateIdempotentClient(token);
        var (rsp, _) =
            await client.PUTAsync<UpdateProfessionalTaxEndpoint, UpdateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateProfessionalTax_WhenConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var configId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new ProfessionalTaxConfiguration
                { OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL" };
            db.ProfessionalTaxConfigurations.Add(config);
            await db.SaveChangesAsync();
            configId = config.Id;
        });

        var invalidToken = "\"999999\"";
        var req = new UpdateProfessionalTaxRequest
            { Id = configId, IfMatch = invalidToken, State = "Delhi", StateCode = "DL" };

        var client = CreateIdempotentClient(invalidToken);
        var (rsp, _) =
            await client.PUTAsync<UpdateProfessionalTaxEndpoint, UpdateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateProfessionalTax_WhenMissingIfMatch_ReturnsBadRequest()
    {
        var req = new UpdateProfessionalTaxRequest { Id = Guid.NewGuid(), State = "Delhi", StateCode = "DL" };

        var client = CreateIdempotentClient(); // Does not add If-Match header
        var (rsp, _) =
            await client.PUTAsync<UpdateProfessionalTaxEndpoint, UpdateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateProfessionalTax_WhenNotExists_ReturnsNotFound()
    {
        var req = new UpdateProfessionalTaxRequest
            { Id = Guid.NewGuid(), IfMatch = "\"1\"", State = "Delhi", StateCode = "DL" };

        var client = CreateIdempotentClient("\"1\"");
        var (rsp, _) =
            await client.PUTAsync<UpdateProfessionalTaxEndpoint, UpdateProfessionalTaxRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}