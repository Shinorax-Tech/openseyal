using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class UpdateEarningComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateEarningComponent_ValidRequest_Succeeds()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"OldName_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                ValueType = ComponentValueType.FlatAmount,
                Status = ComponentStatus.Active,
                IsTaxable = false
            };
            db.EarningComponents.Add(component);
            await db.SaveChangesAsync();

            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(component.xmin);
        });

        var newName = $"UpdatedName_{Guid.NewGuid():N}";
        var req = new UpdateEarningComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            DisplayName = newName,
            EarningType = EarningType.Bonus,
            ValueType = ComponentValueType.Percentage,
            Status = ComponentStatus.Inactive,
            IsTaxable = true
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.PATCHAsync<UpdateEarningComponentEndpoint, UpdateEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<EarningComponent>(componentId);
        updated.ShouldNotBeNull();
        updated.DisplayName.ShouldBe(newName);
        updated.EarningType.ShouldBe(EarningType.Bonus);
        updated.ValueType.ShouldBe(ComponentValueType.Percentage);
        updated.Status.ShouldBe(ComponentStatus.Inactive);
        updated.IsTaxable.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateEarningComponent_DuplicateName_ReturnsConflict()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;
        var conflictName = $"Conflict_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component1 = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Original_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom, Status = ComponentStatus.Active
            };
            var component2 = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = conflictName, EarningType = EarningType.Custom,
                Status = ComponentStatus.Active
            };
            await db.EarningComponents.AddRangeAsync(component1, component2);
            await db.SaveChangesAsync();

            componentId = component1.Id;
            token = ConcurrencyTokenHelper.ToHeader(component1.xmin);
        });

        var req = new UpdateEarningComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            DisplayName = conflictName, // Attempting to steal the other component's name
            EarningType = EarningType.Bonus,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.PATCHAsync<UpdateEarningComponentEndpoint, UpdateEarningComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}