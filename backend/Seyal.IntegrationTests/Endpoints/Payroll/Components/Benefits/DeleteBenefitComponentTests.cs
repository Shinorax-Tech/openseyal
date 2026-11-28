using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class DeleteBenefitComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteBenefitComponent_DeletesSuccessfully()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId,
                BenefitName = $"ToDeleteBen_{Guid.NewGuid():N}",
                BenefitPlan = BenefitPlan.Nps,
                Status = ComponentStatus.Active
            };
            db.BenefitComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new DeleteBenefitComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<BenefitComponent>(componentId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteBenefitComponentEndpoint, DeleteBenefitComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify soft deletion
        var hidden = await FindEntityAsync<BenefitComponent>(componentId);
        hidden.ShouldBeNull();

        var softDeleted = await FindEntityAsync<BenefitComponent>(componentId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}