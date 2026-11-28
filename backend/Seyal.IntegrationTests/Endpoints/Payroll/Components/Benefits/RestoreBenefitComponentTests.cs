using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class RestoreBenefitComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreBenefitComponent_ValidSoftDeleted_Succeeds()
    {
        var componentId = Guid.Empty;
        var componentToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId,
                BenefitName = $"ToRestoreBen_{Guid.NewGuid():N}",
                BenefitPlan = BenefitPlan.Nps,
                Status = ComponentStatus.Inactive,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };
            db.BenefitComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
            componentToken = component.xmin.ToString();
        });

        var req = new RestoreBenefitComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(componentToken);

        var (rsp, _) =
            await client.POSTAsync<RestoreBenefitComponentEndpoint, RestoreBenefitComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<BenefitComponent>(componentId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}