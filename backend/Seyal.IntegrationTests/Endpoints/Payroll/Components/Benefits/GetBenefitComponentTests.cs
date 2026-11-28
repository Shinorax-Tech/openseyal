using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class GetBenefitComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetBenefitComponent_ValidId_ReturnsExpectedPayload()
    {
        var componentId = Guid.Empty;
        var uniqueName = $"Fetch_Ben_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId,
                BenefitName = uniqueName,
                BenefitPlan = BenefitPlan.Nps,
                BenefitCategory = BenefitCategory.Nps,
                IsPreTax = true,
                Status = ComponentStatus.Active
            };
            db.BenefitComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new GetBenefitComponentRequest { Id = componentId };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetBenefitComponentEndpoint, GetBenefitComponentRequest, BenefitComponentResponse>(
                req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(componentId);
        res.BenefitName.ShouldBe(uniqueName);
        res.BenefitPlan.ShouldBe(BenefitPlan.Nps);
        res.IsPreTax.ShouldBeTrue();
    }

    [Fact]
    public async Task GetBenefitComponent_InvalidId_ReturnsNotFound()
    {
        var req = new GetBenefitComponentRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) =
            await client.GETAsync<GetBenefitComponentEndpoint, GetBenefitComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}