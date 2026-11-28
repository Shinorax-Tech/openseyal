using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Statutory.Epf;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.Epf;

public class UpsertEpfTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpsertEpf_WhenNotExists_CreatesNewConfiguration()
    {
        var req = new UpsertEpfRequest
        {
            RegistrationNumber = "NEW-EPF-999",
            DeductionCycle = StatutoryDeductionCycle.Monthly,
            EpfEmployeeContributionRate = 12m,
            EpsSeniorCategoryAge = 58, // Added to pass FluentValidation
            IsActive = true
        };

        var client = CreateIdempotentClient(); // Mutating endpoint (PUT) requires Idempotency
        var (rsp, res) = await client.PUTAsync<UpsertEpfEndpoint, UpsertEpfRequest, EpfResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.RegistrationNumber.ShouldBe("NEW-EPF-999");
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        // Verify in DB
        var inDb = await ExecuteDbContextAsync(db =>
                       db.EpfConfigurations.FirstOrDefaultAsync(e => e.OrganizationId == DefaultOrganizationId));
        inDb.ShouldNotBeNull();
        inDb.RegistrationNumber.ShouldBe("NEW-EPF-999");
    }

    [Fact]
    public async Task UpsertEpf_WhenExists_UpdatesSuccessfully()
    {
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new EpfConfiguration
                { OrganizationId = DefaultOrganizationId, RegistrationNumber = "OLD", IsActive = true };
            db.EpfConfigurations.Add(config);
            await db.SaveChangesAsync();
            token = ConcurrencyTokenHelper.ToHeader(config.xmin);
        });

        var req = new UpsertEpfRequest
        {
            IfMatch = token,
            RegistrationNumber = "UPDATED",
            DeductionCycle = StatutoryDeductionCycle.HalfYearly,
            EpfEmployeeContributionRate = 10m,
            EpsSeniorCategoryAge = 58 // Added to pass FluentValidation
        };

        var client = CreateIdempotentClient(token);
        var (rsp, res) = await client.PUTAsync<UpsertEpfEndpoint, UpsertEpfRequest, EpfResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.RegistrationNumber.ShouldBe("UPDATED");

        var inDb = await ExecuteDbContextAsync(db =>
                       db.EpfConfigurations.FirstOrDefaultAsync(e => e.OrganizationId == DefaultOrganizationId));
        inDb!.RegistrationNumber.ShouldBe("UPDATED");
    }

    [Fact]
    public async Task UpsertEpf_WhenExistsAndNoIfMatch_ReturnsBadRequest()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EpfConfigurations.Add(new() { OrganizationId = DefaultOrganizationId, RegistrationNumber = "OLD" });
            await db.SaveChangesAsync();
        });

        var req = new UpsertEpfRequest
        {
            RegistrationNumber = "UPDATED",
            EpfEmployeeContributionRate = 12m,
            EpsSeniorCategoryAge = 58
        };

        // Omit IfMatch token intentionally
        var client = CreateIdempotentClient();
        var (rsp, _) = await client.PUTAsync<UpsertEpfEndpoint, UpsertEpfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid or missing If-Match header.");
    }

    [Fact]
    public async Task UpsertEpf_WhenConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.EpfConfigurations.Add(new() { OrganizationId = DefaultOrganizationId, RegistrationNumber = "OLD" });
            await db.SaveChangesAsync();
        });

        var invalidToken = "\"9999999\"";
        var req = new UpsertEpfRequest
        {
            IfMatch = invalidToken,
            RegistrationNumber = "UPDATED",
            EpfEmployeeContributionRate = 12m,
            EpsSeniorCategoryAge = 58 // Added to pass FluentValidation
        };

        var client = CreateIdempotentClient(invalidToken);
        var (rsp, _) = await client.PUTAsync<UpsertEpfEndpoint, UpsertEpfRequest, EmptyResponse>(req);

        // Standard EF Core Concurrency exception maps to 412
        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpsertEpf_WithInvalidData_ReturnsBadRequest()
    {
        var req = new UpsertEpfRequest
        {
            RegistrationNumber = "NEW",
            EpsSeniorCategoryAge = 58,
            EpfEmployeeContributionRate = 150m
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.PUTAsync<UpsertEpfEndpoint, UpsertEpfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("between 0 and 100");
    }
}