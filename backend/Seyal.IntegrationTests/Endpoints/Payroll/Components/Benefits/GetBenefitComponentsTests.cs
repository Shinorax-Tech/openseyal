using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class GetBenefitComponentsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetBenefitComponents_Filtering_Succeeds()
    {
        var uniquePrefix = $"BenFilter_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            await db.BenefitComponents.AddRangeAsync(
                new BenefitComponent
                {
                    OrganizationId = DefaultOrganizationId, BenefitName = $"{uniquePrefix}_1",
                    BenefitPlan = BenefitPlan.Vpf,
                    Status = ComponentStatus.Active
                },
                new BenefitComponent
                {
                    OrganizationId = DefaultOrganizationId, BenefitName = $"{uniquePrefix}_2",
                    BenefitPlan = BenefitPlan.Nps,
                    Status = ComponentStatus.Active
                },
                new BenefitComponent
                {
                    OrganizationId = DefaultOrganizationId, BenefitName = "Ignored Benefit Component",
                    BenefitPlan = BenefitPlan.OtherNonTaxableBenefit,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        // Gridify 'StartsWith' syntax is 'Property^Value'
        var req = new GetBenefitComponentsRequest
        {
            Filter = $"BenefitName^{uniquePrefix}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetBenefitComponentsEndpoint, GetBenefitComponentsRequest, Paging<BenefitComponentResponse>>(
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.All(c => c.BenefitName.StartsWith(uniquePrefix)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetBenefitComponents_IncludeDeleted_RespectsFlag()
    {
        var uniqueName = $"DeletedBen_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.BenefitComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    BenefitName = uniqueName,
                    BenefitPlan = BenefitPlan.Nps,
                    Status = ComponentStatus.Inactive,
                    DeletedAt = DateTime.UtcNow // Soft deleted
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetBenefitComponentsRequest { Filter = $"BenefitName={uniqueName}" };
        var (rspActive, resActive) =
            await client
                .GETAsync<GetBenefitComponentsEndpoint, GetBenefitComponentsRequest, Paging<BenefitComponentResponse>>(
                    reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(0);

        // With IncludeDeleted
        var reqDeleted = new GetBenefitComponentsRequest
            { Filter = $"BenefitName={uniqueName}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client
                .GETAsync<GetBenefitComponentsEndpoint, GetBenefitComponentsRequest, Paging<BenefitComponentResponse>>(
                    reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
    }
}