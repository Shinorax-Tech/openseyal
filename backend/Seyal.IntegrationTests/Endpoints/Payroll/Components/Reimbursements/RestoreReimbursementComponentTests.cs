using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class RestoreReimbursementComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreReimbursementComponent_ValidSoftDeleted_Succeeds()
    {
        var componentId = Guid.Empty;
        var componentToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"ToRestoreReimb_{Guid.NewGuid():N}",
                ReimbursementType = ReimbursementType.FuelReimbursement,
                Status = ComponentStatus.Inactive,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
            componentToken = component.xmin.ToString();
        });

        var req = new RestoreReimbursementComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(componentToken);

        var (rsp, _) =
            await client
                .POSTAsync<RestoreReimbursementComponentEndpoint, RestoreReimbursementComponentRequest,
                    EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<ReimbursementComponent>(componentId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}