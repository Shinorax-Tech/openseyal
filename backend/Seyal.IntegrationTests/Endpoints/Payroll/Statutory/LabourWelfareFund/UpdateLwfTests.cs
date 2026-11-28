using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Statutory.LabourWelfareFund;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.LabourWelfareFund;

public class UpdateLwfTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateLwf_WhenValidPayload_UpdatesSuccessfully()
    {
        var configId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var config = new LabourWelfareFundConfiguration
            {
                OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL",
                EmployeeContributionAmount = 10m
            };
            db.LabourWelfareFundConfigurations.Add(config);
            await db.SaveChangesAsync();
            configId = config.Id;
            token = ConcurrencyTokenHelper.ToHeader(config.xmin);
        });

        var req = new UpdateLwfRequest
        {
            Id = configId,
            IfMatch = token,
            State = "Delhi",
            StateCode = "DL",
            EmployeeContributionAmount = 20m, // Updated
            EmployerContributionAmount = 40m,
            DeductionCycle = StatutoryDeductionCycle.Monthly,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient(token);
        var (rsp, _) = await client.PATCHAsync<UpdateLwfEndpoint, UpdateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var inDb = await FindEntityAsync<LabourWelfareFundConfiguration>(configId);
        inDb.ShouldNotBeNull();
        inDb.EmployeeContributionAmount.ShouldBe(20m);
    }

    [Fact]
    public async Task UpdateLwf_WhenStateChangedToExisting_ReturnsConflict()
    {
        var configId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var configToUpdate = new LabourWelfareFundConfiguration
                { OrganizationId = DefaultOrganizationId, State = "Delhi", StateCode = "DL" };
            var existingConfig = new LabourWelfareFundConfiguration
                { OrganizationId = DefaultOrganizationId, State = "Haryana", StateCode = "HR" };

            await db.LabourWelfareFundConfigurations.AddRangeAsync(configToUpdate, existingConfig);
            await db.SaveChangesAsync();

            configId = configToUpdate.Id;
            token = ConcurrencyTokenHelper.ToHeader(configToUpdate.xmin);
        });

        var req = new UpdateLwfRequest
            { Id = configId, IfMatch = token, State = "Haryana", StateCode = "HR" }; // Conflict

        var client = CreateIdempotentClient(token);
        var (rsp, _) = await client.PATCHAsync<UpdateLwfEndpoint, UpdateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateLwf_WhenConcurrencyMismatch_ReturnsPreconditionFailed()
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

        var invalidToken = "\"999999\"";
        var req = new UpdateLwfRequest { Id = configId, IfMatch = invalidToken, State = "Delhi", StateCode = "DL" };

        var client = CreateIdempotentClient(invalidToken);
        var (rsp, _) = await client.PATCHAsync<UpdateLwfEndpoint, UpdateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateLwf_WhenMissingIfMatch_ReturnsBadRequest()
    {
        var req = new UpdateLwfRequest { Id = Guid.NewGuid(), State = "Delhi", StateCode = "DL" };

        var client = CreateIdempotentClient(); // Does not add If-Match header
        var (rsp, _) = await client.PATCHAsync<UpdateLwfEndpoint, UpdateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateLwf_WhenNotExists_ReturnsNotFound()
    {
        var req = new UpdateLwfRequest { Id = Guid.NewGuid(), IfMatch = "\"1\"", State = "Delhi", StateCode = "DL" };

        var client = CreateIdempotentClient("\"1\"");
        var (rsp, _) = await client.PATCHAsync<UpdateLwfEndpoint, UpdateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}