using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class GetEarningComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetEarningComponent_ValidId_ReturnsExpectedPayload()
    {
        var componentId = Guid.Empty;
        var uniqueName = $"Fetch_Comp_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = uniqueName,
                EarningType = EarningType.Bonus,
                ValueType = ComponentValueType.Percentage,
                IsTaxable = true,
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new GetEarningComponentRequest { Id = componentId };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetEarningComponentEndpoint, GetEarningComponentRequest, EarningComponentResponse>(
                req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(componentId);
        res.DisplayName.ShouldBe(uniqueName);
        res.EarningType.ShouldBe(EarningType.Bonus);
        res.ValueType.ShouldBe(ComponentValueType.Percentage);
        res.IsTaxable.ShouldBeTrue();
    }

    [Fact]
    public async Task GetEarningComponent_InvalidId_ReturnsNotFound()
    {
        var req = new GetEarningComponentRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) =
            await client.GETAsync<GetEarningComponentEndpoint, GetEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}