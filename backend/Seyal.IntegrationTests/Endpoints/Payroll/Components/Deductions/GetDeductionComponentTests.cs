using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Deductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Deductions;

public class GetDeductionComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetDeductionComponent_ValidId_ReturnsExpectedPayload()
    {
        var componentId = Guid.Empty;
        var uniqueName = $"Fetch_Ded_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId,
                DeductionName = uniqueName,
                DeductionType = DeductionType.Notice,
                IsRecurring = false,
                IsPreTax = false,
                IsUserConfigurable = false,
                Status = ComponentStatus.Active
            };
            db.DeductionComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new GetDeductionComponentRequest { Id = componentId };
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetDeductionComponentEndpoint, GetDeductionComponentRequest, DeductionComponentResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(componentId);
        res.DeductionName.ShouldBe(uniqueName);
        res.DeductionType.ShouldBe(DeductionType.Notice);
        res.IsRecurring.ShouldBeFalse();
        res.IsUserConfigurable.ShouldBeFalse();
    }

    [Fact]
    public async Task GetDeductionComponent_InvalidId_ReturnsNotFound()
    {
        var req = new GetDeductionComponentRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) =
            await client.GETAsync<GetDeductionComponentEndpoint, GetDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}