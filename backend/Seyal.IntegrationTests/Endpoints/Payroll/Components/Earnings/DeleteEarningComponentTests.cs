using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class DeleteEarningComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteEarningComponent_UserConfigurable_DeletesSuccessfully()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"ToDelete_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Active,
                IsUserConfigurable = true
            };
            db.EarningComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new DeleteEarningComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<EarningComponent>(componentId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteEarningComponentEndpoint, DeleteEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify soft deletion
        var hidden = await FindEntityAsync<EarningComponent>(componentId);
        hidden.ShouldBeNull();

        var softDeleted = await FindEntityAsync<EarningComponent>(componentId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteEarningComponent_SystemConfigured_ReturnsConflict()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"SystemBasic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic,
                Status = ComponentStatus.Active,
                IsUserConfigurable = false // System component
            };
            db.EarningComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new DeleteEarningComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<EarningComponent>(componentId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteEarningComponentEndpoint, DeleteEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("System-configured components cannot be deleted");
    }
}