using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class RestoreEarningComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreEarningComponent_ValidSoftDeleted_Succeeds()
    {
        var componentId = Guid.Empty;
        var componentToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"ToRestore_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Inactive,
                IsUserConfigurable = true,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };
            db.EarningComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
            componentToken = component.xmin.ToString();
        });

        var req = new RestoreEarningComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(componentToken);

        var (rsp, _) =
            await client.POSTAsync<RestoreEarningComponentEndpoint, RestoreEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<EarningComponent>(componentId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }
}