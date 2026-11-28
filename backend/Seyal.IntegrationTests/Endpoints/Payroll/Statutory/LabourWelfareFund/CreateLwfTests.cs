using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Statutory.LabourWelfareFund;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Statutory.LabourWelfareFund;

public class CreateLwfTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateLwf_WhenValidPayload_ReturnsCreated()
    {
        var req = new CreateLwfRequest
        {
            State = "Maharashtra",
            StateCode = "MH",
            EmployeeContributionAmount = 12m,
            EmployerContributionAmount = 36m,
            DeductionCycle = StatutoryDeductionCycle.HalfYearly,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient();
        var (rsp, res) = await client.POSTAsync<CreateLwfEndpoint, CreateLwfRequest, LwfResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.State.ShouldBe("Maharashtra");
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
        rsp.Headers.Location.ShouldNotBeNull();

        var inDb = await ExecuteDbContextAsync(db =>
                       db.LabourWelfareFundConfigurations.FirstOrDefaultAsync(l => l.Id == res.Id));
        inDb.ShouldNotBeNull();
        inDb.State.ShouldBe("Maharashtra");
    }

    [Fact]
    public async Task CreateLwf_WhenStateAlreadyExists_ReturnsConflict()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LabourWelfareFundConfigurations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    State = "Karnataka",
                    StateCode = "KA"
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateLwfRequest
        {
            State = "Karnataka", // Duplicate state
            StateCode = "KA",
            EmployeeContributionAmount = 10m
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreateLwfEndpoint, CreateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }

    [Fact]
    public async Task CreateLwf_WhenInvalidData_ReturnsBadRequest()
    {
        var req = new CreateLwfRequest
        {
            State = "Goa",
            StateCode = "GA",
            EmployeeContributionAmount = -5m // Invalid: Must be >= 0
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<CreateLwfEndpoint, CreateLwfRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("EmployeeContributionAmount");
    }
}