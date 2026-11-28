using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class GetReimbursementComponentsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetReimbursementComponents_Filtering_Succeeds()
    {
        var uniquePrefix = $"ReimbFilter_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            await db.ReimbursementComponents.AddRangeAsync(
                new ReimbursementComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = $"{uniquePrefix}_1",
                    ReimbursementType = ReimbursementType.FuelReimbursement,
                    Status = ComponentStatus.Active
                },
                new ReimbursementComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = $"{uniquePrefix}_2",
                    ReimbursementType = ReimbursementType.MedicalReimbursement,
                    Status = ComponentStatus.Active
                },
                new ReimbursementComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Ignored Reimb Component",
                    ReimbursementType = ReimbursementType.Custom,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        // Gridify 'StartsWith' syntax is 'Property^Value'
        var req = new GetReimbursementComponentsRequest
        {
            Filter = $"DisplayName^{uniquePrefix}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetReimbursementComponentsEndpoint, GetReimbursementComponentsRequest,
                    Paging<ReimbursementComponentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.All(c => c.DisplayName.StartsWith(uniquePrefix)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetReimbursementComponents_IncludeDeleted_RespectsFlag()
    {
        var uniqueName = $"DeletedReimb_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.ReimbursementComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    DisplayName = uniqueName,
                    ReimbursementType = ReimbursementType.FuelReimbursement,
                    Status = ComponentStatus.Inactive,
                    DeletedAt = DateTime.UtcNow // Soft deleted
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetReimbursementComponentsRequest { Filter = $"DisplayName={uniqueName}" };
        var (rspActive, resActive) =
            await client
                .GETAsync<GetReimbursementComponentsEndpoint, GetReimbursementComponentsRequest,
                    Paging<ReimbursementComponentResponse>>(reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(0);

        // With IncludeDeleted
        var reqDeleted = new GetReimbursementComponentsRequest
            { Filter = $"DisplayName={uniqueName}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client
                .GETAsync<GetReimbursementComponentsEndpoint, GetReimbursementComponentsRequest,
                    Paging<ReimbursementComponentResponse>>(reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
    }
}