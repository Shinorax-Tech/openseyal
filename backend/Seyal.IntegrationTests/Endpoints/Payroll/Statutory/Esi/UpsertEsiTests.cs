using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Statutory.Esi;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.Esi;

public class UpsertEsiTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpsertEsi_WhenNotExists_CreatesNewConfiguration()
    {
        var req = new UpsertEsiRequest
        {
            RegistrationNumber = "NEW-ESI-999",
            DeductionCycle = StatutoryDeductionCycle.Monthly,
            EmployeeContributionRate = 0.75m,
            EmployerContributionRate = 3.25m,
            IsActive = true
        };

        var client = CreateIdempotentClient();
        var (rsp, res) = await client.PUTAsync<UpsertEsiEndpoint, UpsertEsiRequest, EsiResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.RegistrationNumber.ShouldBe("NEW-ESI-999");
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        var inDb = await ExecuteDbContextAsync(db =>
                       db.EsiConfigurations.FirstOrDefaultAsync(e => e.OrganizationId == DefaultOrganizationId));
        inDb.ShouldNotBeNull();
        inDb.RegistrationNumber.ShouldBe("NEW-ESI-999");
    }

    [Fact]
    public async Task UpsertEsi_WhenExists_UpdatesSuccessfully()
    {
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new EsiConfiguration
                { OrganizationId = DefaultOrganizationId, RegistrationNumber = "OLD", IsActive = true };
            db.EsiConfigurations.Add(config);
            await db.SaveChangesAsync();
            token = ConcurrencyTokenHelper.ToHeader(config.xmin);
        });

        var req = new UpsertEsiRequest
        {
            IfMatch = token,
            RegistrationNumber = "UPDATED",
            DeductionCycle = StatutoryDeductionCycle.HalfYearly,
            EmployeeContributionRate = 1.0m,
            EmployerContributionRate = 4.0m
        };

        var client = CreateIdempotentClient(token);
        var (rsp, res) = await client.PUTAsync<UpsertEsiEndpoint, UpsertEsiRequest, EsiResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.RegistrationNumber.ShouldBe("UPDATED");
        res.EmployeeContributionRate.ShouldBe(1.0m);
    }

    [Fact]
    public async Task UpsertEsi_WhenExistsAndNoIfMatch_ReturnsBadRequest()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EsiConfigurations.Add(new() { OrganizationId = DefaultOrganizationId, RegistrationNumber = "OLD" });
            await db.SaveChangesAsync();
        });

        var req = new UpsertEsiRequest { RegistrationNumber = "UPDATED", EmployeeContributionRate = 0.75m };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.PUTAsync<UpsertEsiEndpoint, UpsertEsiRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid or missing If-Match header.");
    }

    [Fact]
    public async Task UpsertEsi_WhenConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EsiConfigurations.Add(new() { OrganizationId = DefaultOrganizationId, RegistrationNumber = "OLD" });
            await db.SaveChangesAsync();
        });

        var invalidToken = "\"9999999\"";
        var req = new UpsertEsiRequest
            { IfMatch = invalidToken, RegistrationNumber = "UPDATED", EmployeeContributionRate = 0.75m };

        var client = CreateIdempotentClient(invalidToken);
        var (rsp, _) = await client.PUTAsync<UpsertEsiEndpoint, UpsertEsiRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpsertEsi_WithInvalidData_ReturnsBadRequest()
    {
        var req = new UpsertEsiRequest
        {
            RegistrationNumber = "NEW",
            EmployeeContributionRate = 150m // Invalid: Must be 0-100
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.PUTAsync<UpsertEsiEndpoint, UpsertEsiRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("between 0 and 100");
    }
}