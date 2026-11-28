using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class UpdateReimbursementComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateReimbursementComponent_ValidRequest_Succeeds()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"OldReimbName_{Guid.NewGuid():N}",
                ReimbursementType = ReimbursementType.Custom,
                MaxLimit = 2000m,
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();

            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(component.xmin);
        });

        var newName = $"UpdatedReimbName_{Guid.NewGuid():N}";
        var req = new UpdateReimbursementComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            DisplayName = newName,
            ReimbursementType = ReimbursementType.MedicalReimbursement,
            MaxLimit = 3500m,
            CarryForwardOption = CarryForwardOption.YearEnd,
            Status = ComponentStatus.Inactive
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateReimbursementComponentEndpoint, UpdateReimbursementComponentRequest,
                    EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<ReimbursementComponent>(componentId);
        updated.ShouldNotBeNull();
        updated.DisplayName.ShouldBe(newName);
        updated.ReimbursementType.ShouldBe(ReimbursementType.MedicalReimbursement);
        updated.MaxLimit.ShouldBe(3500m);
        updated.Status.ShouldBe(ComponentStatus.Inactive);
    }

    [Fact]
    public async Task UpdateReimbursementComponent_DuplicateName_ReturnsConflict()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;
        var conflictName = $"Conflict_Reimb_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component1 = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Original_Reimb_{Guid.NewGuid():N}",
                ReimbursementType = ReimbursementType.Custom, Status = ComponentStatus.Active
            };
            var component2 = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = conflictName,
                ReimbursementType = ReimbursementType.Custom,
                Status = ComponentStatus.Active
            };
            await db.ReimbursementComponents.AddRangeAsync(component1, component2);
            await db.SaveChangesAsync();

            componentId = component1.Id;
            token = ConcurrencyTokenHelper.ToHeader(component1.xmin);
        });

        var req = new UpdateReimbursementComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            DisplayName = conflictName, // Attempting to steal the other component's name
            ReimbursementType = ReimbursementType.Custom,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client
                .PATCHAsync<UpdateReimbursementComponentEndpoint, UpdateReimbursementComponentRequest,
                    EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}