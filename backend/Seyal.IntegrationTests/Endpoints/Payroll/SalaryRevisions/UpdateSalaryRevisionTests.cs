using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class UpdateSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task UpdateSalaryRevision_ValidatesDateAgainstActiveSalaryStart(bool sameStartDate)
    {
        var revisionId = Guid.Empty;
        var token = string.Empty;
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 1, 1), PayoutMonth = new(2025, 1, 31),
                PreviousCtc = 100000m, RevisedCtc = 120000m, RevisionStatus = RevisionStatus.Pending
            };
            db.Salaries.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    EffectiveFrom = new(2025, sameStartDate ? 2 : 1, 1), AnnualCtc = 100000m
                });
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(revision.xmin);
        });

        var req = new UpdateSalaryRevisionRequest
        {
            Id = revisionId, IfMatch = token,
            EffectiveFrom = new(2025, 2, 1), PayoutMonth = new(2025, 2, 28),
            RevisedCtc = 150000m,
            Components =
            [
                new()
                {
                    ComponentId = componentId, ComponentType = PayslipLineItemType.Earning,
                    CalculationType = ComponentValueType.FlatAmount, Value = 60000m
                }
            ]
        };

        var client = CreateIdempotentClient(token);
        var (rsp, _) =
            await client.PATCHAsync<UpdateSalaryRevisionEndpoint, UpdateSalaryRevisionRequest, EmptyResponse>(req);

        if (sameStartDate)
        {
            rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await rsp.Content.ReadAsStringAsync()).ShouldContain("EffectiveFrom must be later");
            var unchanged = await FindEntityAsync<SalaryRevision>(revisionId);
            unchanged!.EffectiveFrom.ShouldBe(new(2025, 1, 1));

            return;
        }

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<SalaryRevision>(revisionId);
        updated.ShouldNotBeNull();
        updated.RevisedCtc.ShouldBe(150000m);
        updated.EffectiveFrom.ShouldBe(new(2025, 2, 1));
    }

    [Fact]
    public async Task UpdateSalaryRevision_NonPendingStatus_ReturnsConflict()
    {
        var revisionId = Guid.Empty;
        var token = string.Empty;
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 1, 1), PayoutMonth = new(2025, 1, 31),
                PreviousCtc = 100000m, RevisedCtc = 120000m, RevisionStatus = RevisionStatus.Approved // Status Approved
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(revision.xmin);
        });

        var req = new UpdateSalaryRevisionRequest
        {
            Id = revisionId, IfMatch = token,
            EffectiveFrom = new(2025, 2, 1), PayoutMonth = new(2025, 2, 28), RevisedCtc = 150000m,
            Components =
            [
                new()
                {
                    ComponentId = componentId, ComponentType = PayslipLineItemType.Earning,
                    CalculationType = ComponentValueType.FlatAmount, Value = 60000m
                }
            ]
        };

        var client = CreateIdempotentClient(token);
        var (rsp, _) =
            await client.PATCHAsync<UpdateSalaryRevisionEndpoint, UpdateSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}