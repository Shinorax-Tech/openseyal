using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Deductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Deductions;

public class RestoreDeductionComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreDeductionComponent_ValidSoftDeleted_Succeeds()
    {
        var componentId = Guid.Empty;
        var componentToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId,
                DeductionName = $"ToRestoreDed_{Guid.NewGuid():N}",
                DeductionType = DeductionType.Custom,
                Status = ComponentStatus.Inactive,
                IsUserConfigurable = true,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };
            db.DeductionComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
            componentToken = component.xmin.ToString();
        });

        var req = new RestoreDeductionComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(componentToken);

        var (rsp, _) =
            await client
                .POSTAsync<RestoreDeductionComponentEndpoint, RestoreDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<DeductionComponent>(componentId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}