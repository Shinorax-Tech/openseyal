using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Deductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Deductions;

public class GetDeductionComponentsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDeductionComponents_Filtering_Succeeds()
    {
        var uniquePrefix = $"DedFilter_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            await db.DeductionComponents.AddRangeAsync(
                new DeductionComponent
                {
                    OrganizationId = DefaultOrganizationId, DeductionName = $"{uniquePrefix}_1",
                    DeductionType = DeductionType.Custom,
                    Status = ComponentStatus.Active
                },
                new DeductionComponent
                {
                    OrganizationId = DefaultOrganizationId, DeductionName = $"{uniquePrefix}_2",
                    DeductionType = DeductionType.Notice,
                    Status = ComponentStatus.Active
                },
                new DeductionComponent
                {
                    OrganizationId = DefaultOrganizationId, DeductionName = "Ignored Ded Component",
                    DeductionType = DeductionType.Custom,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        // Gridify 'StartsWith' syntax is 'Property^Value'
        var req = new GetDeductionComponentsRequest
        {
            Filter = $"DeductionName^{uniquePrefix}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetDeductionComponentsEndpoint, GetDeductionComponentsRequest,
                    Paging<DeductionComponentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.All(c => c.DeductionName.StartsWith(uniquePrefix)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetDeductionComponents_IncludeDeleted_RespectsFlag()
    {
        var uniqueName = $"DeletedDed_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.DeductionComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    DeductionName = uniqueName,
                    DeductionType = DeductionType.Custom,
                    Status = ComponentStatus.Inactive,
                    DeletedAt = DateTime.UtcNow // Soft deleted
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetDeductionComponentsRequest { Filter = $"DeductionName={uniqueName}" };
        var (rspActive, resActive) =
            await client
                .GETAsync<GetDeductionComponentsEndpoint, GetDeductionComponentsRequest,
                    Paging<DeductionComponentResponse>>(reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(0);

        // With IncludeDeleted
        var reqDeleted = new GetDeductionComponentsRequest
            { Filter = $"DeductionName={uniqueName}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client
                .GETAsync<GetDeductionComponentsEndpoint, GetDeductionComponentsRequest,
                    Paging<DeductionComponentResponse>>(reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
    }
}