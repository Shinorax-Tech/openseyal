using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class GetEarningComponentsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetEarningComponents_Filtering_Succeeds()
    {
        var uniquePrefix = $"ListFilter_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            await db.EarningComponents.AddRangeAsync(
                new EarningComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = $"{uniquePrefix}_1",
                    EarningType = EarningType.Basic,
                    Status = ComponentStatus.Active
                },
                new EarningComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = $"{uniquePrefix}_2",
                    EarningType = EarningType.Custom,
                    Status = ComponentStatus.Active
                },
                new EarningComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Ignored Component",
                    EarningType = EarningType.Bonus,
                    Status = ComponentStatus.Active
                });
            await db.SaveChangesAsync();
        });

        var req = new GetEarningComponentsRequest
        {
            Filter = $"DisplayName^{uniquePrefix}"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetEarningComponentsEndpoint, GetEarningComponentsRequest, Paging<EarningComponentResponse>>(
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(2);
        res.Data.All(c => c.DisplayName.StartsWith(uniquePrefix)).ShouldBeTrue();
    }

    [Fact]
    public async Task GetEarningComponents_IncludeDeleted_RespectsFlag()
    {
        var uniqueName = $"DeletedComp_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.EarningComponents.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    DisplayName = uniqueName,
                    EarningType = EarningType.Basic,
                    Status = ComponentStatus.Inactive,
                    DeletedAt = DateTime.UtcNow // Soft deleted
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetEarningComponentsRequest { Filter = $"DisplayName={uniqueName}" };
        var (rspActive, resActive) =
            await client
                .GETAsync<GetEarningComponentsEndpoint, GetEarningComponentsRequest, Paging<EarningComponentResponse>>(
                    reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(0);

        // With IncludeDeleted
        var reqDeleted = new GetEarningComponentsRequest
            { Filter = $"DisplayName={uniqueName}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client
                .GETAsync<GetEarningComponentsEndpoint, GetEarningComponentsRequest, Paging<EarningComponentResponse>>(
                    reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
    }
}