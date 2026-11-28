using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Components.Deductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Deductions;

public class DeleteDeductionComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteDeductionComponent_UserConfigurable_DeletesSuccessfully()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId,
                DeductionName = $"ToDeleteDed_{Guid.NewGuid():N}",
                DeductionType = DeductionType.Custom,
                Status = ComponentStatus.Active,
                IsUserConfigurable = true
            };
            db.DeductionComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new DeleteDeductionComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<DeductionComponent>(componentId));

        var (rsp, _) =
            await client
                .DELETEAsync<DeleteDeductionComponentEndpoint, DeleteDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify soft deletion
        var hidden = await FindEntityAsync<DeductionComponent>(componentId);
        hidden.ShouldBeNull();

        var softDeleted = await FindEntityAsync<DeductionComponent>(componentId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteDeductionComponent_SystemConfigured_ReturnsConflict()
    {
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId,
                DeductionName = $"SystemNotice_{Guid.NewGuid():N}",
                DeductionType = DeductionType.Notice,
                Status = ComponentStatus.Active,
                IsUserConfigurable = false // System component
            };
            db.DeductionComponents.Add(component);
            await db.SaveChangesAsync();
            componentId = component.Id;
        });

        var req = new DeleteDeductionComponentRequest { Id = componentId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<DeductionComponent>(componentId));

        var (rsp, _) =
            await client
                .DELETEAsync<DeleteDeductionComponentEndpoint, DeleteDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("System-configured deduction components cannot be deleted");
    }
}