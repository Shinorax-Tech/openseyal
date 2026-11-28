using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Deductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Deductions;

public class UpdateDeductionComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateDeductionComponent_ValidRequest_Succeeds()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId,
                DeductionName = $"OldDedName_{Guid.NewGuid():N}",
                DeductionType = DeductionType.Custom,
                IsRecurring = false,
                Status = ComponentStatus.Active,
                IsUserConfigurable = true
            };
            db.DeductionComponents.Add(component);
            await db.SaveChangesAsync();

            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(component.xmin);
        });

        var newName = $"UpdatedDedName_{Guid.NewGuid():N}";
        var req = new UpdateDeductionComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            DeductionName = newName,
            DeductionType = DeductionType.Notice,
            IsRecurring = true,
            Status = ComponentStatus.Inactive
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateDeductionComponentEndpoint, UpdateDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<DeductionComponent>(componentId);
        updated.ShouldNotBeNull();
        updated.DeductionName.ShouldBe(newName);
        updated.DeductionType.ShouldBe(DeductionType.Notice);
        updated.IsRecurring.ShouldBeTrue();
        updated.Status.ShouldBe(ComponentStatus.Inactive);
    }

    [Fact]
    public async Task UpdateDeductionComponent_DuplicateName_ReturnsConflict()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;
        var conflictName = $"Conflict_Ded_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component1 = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId, DeductionName = $"Original_Ded_{Guid.NewGuid():N}",
                DeductionType = DeductionType.Custom, Status = ComponentStatus.Active
            };
            var component2 = new DeductionComponent
            {
                OrganizationId = DefaultOrganizationId, DeductionName = conflictName,
                DeductionType = DeductionType.Custom,
                Status = ComponentStatus.Active
            };
            await db.DeductionComponents.AddRangeAsync(component1, component2);
            await db.SaveChangesAsync();

            componentId = component1.Id;
            token = ConcurrencyTokenHelper.ToHeader(component1.xmin);
        });

        var req = new UpdateDeductionComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            DeductionName = conflictName, // Attempting to steal the other component's name
            DeductionType = DeductionType.Custom,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateDeductionComponentEndpoint, UpdateDeductionComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}