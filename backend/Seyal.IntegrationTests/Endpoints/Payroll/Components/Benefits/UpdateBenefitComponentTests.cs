using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class UpdateBenefitComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateBenefitComponent_ValidRequest_Succeeds()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId,
                BenefitName = $"OldBenName_{Guid.NewGuid():N}",
                BenefitPlan = BenefitPlan.OtherNonTaxableBenefit,
                IsPreTax = false,
                Status = ComponentStatus.Active
            };
            db.BenefitComponents.Add(component);
            await db.SaveChangesAsync();

            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(component.xmin);
        });

        var newName = $"UpdatedBenName_{Guid.NewGuid():N}";
        var req = new UpdateBenefitComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            BenefitName = newName,
            BenefitPlan = BenefitPlan.Nps,
            IsPreTax = true,
            Status = ComponentStatus.Inactive
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.PATCHAsync<UpdateBenefitComponentEndpoint, UpdateBenefitComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<BenefitComponent>(componentId);
        updated.ShouldNotBeNull();
        updated.BenefitName.ShouldBe(newName);
        updated.BenefitPlan.ShouldBe(BenefitPlan.Nps);
        updated.IsPreTax.ShouldBeTrue();
        updated.Status.ShouldBe(ComponentStatus.Inactive);
    }

    [Fact]
    public async Task UpdateBenefitComponent_DuplicateName_ReturnsConflict()
    {
        var componentId = Guid.Empty;
        var token = string.Empty;
        var conflictName = $"Conflict_Ben_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var component1 = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId, BenefitName = $"Original_Ben_{Guid.NewGuid():N}",
                BenefitPlan = BenefitPlan.Vpf, Status = ComponentStatus.Active
            };
            var component2 = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId, BenefitName = conflictName, BenefitPlan = BenefitPlan.Vpf,
                Status = ComponentStatus.Active
            };
            await db.BenefitComponents.AddRangeAsync(component1, component2);
            await db.SaveChangesAsync();

            componentId = component1.Id;
            token = ConcurrencyTokenHelper.ToHeader(component1.xmin);
        });

        var req = new UpdateBenefitComponentRequest
        {
            Id = componentId,
            IfMatch = token,
            BenefitName = conflictName, // Attempting to steal the other component's name
            BenefitPlan = BenefitPlan.Vpf,
            Status = ComponentStatus.Active
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.PATCHAsync<UpdateBenefitComponentEndpoint, UpdateBenefitComponentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }
}