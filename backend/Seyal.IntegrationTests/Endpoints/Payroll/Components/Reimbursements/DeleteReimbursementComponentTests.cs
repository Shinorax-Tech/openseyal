using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class DeleteReimbursementComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteReimbursementComponent_DeletesSuccessfully()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"ToDeleteReimb_{Guid.NewGuid():N}",
                ReimbursementType = ReimbursementType.FuelReimbursement,
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new DeleteReimbursementComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<ReimbursementComponent>(componentId));

        var (rsp, _) =
            await client
                .DELETEAsync<DeleteReimbursementComponentEndpoint, DeleteReimbursementComponentRequest,
                    EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify soft deletion
        var hidden = await FindEntityAsync<ReimbursementComponent>(componentId);
        hidden.ShouldBeNull();

        var softDeleted = await FindEntityAsync<ReimbursementComponent>(componentId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}