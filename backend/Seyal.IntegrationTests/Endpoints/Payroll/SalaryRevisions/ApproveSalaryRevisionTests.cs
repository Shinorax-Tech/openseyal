using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class ApproveSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ApproveSalaryRevision_ValidPending_ApprovesAndUpdatesTimeline()
    {
        var revisionId = Guid.Empty;
        var token = string.Empty;
        var oldSalaryId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var oldSalary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2024, 1, 1), AnnualCtc = 100000m
            };
            db.Salaries.Add(oldSalary);

            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                PreviousCtc = 100000m, RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Pending,
                Components =
                [
                    new()
                    {
                        ComponentId = component.Id, ComponentType = PayslipLineItemType.Earning,
                        CalculationType = ComponentValueType.FlatAmount, Value = 75000m
                    }
                ]
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
            oldSalaryId = oldSalary.Id;
            token = ConcurrencyTokenHelper.ToHeader(revision.xmin);
        });

        var req = new ApproveSalaryRevisionRequest { Id = revisionId, IfMatch = token };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client.POSTAsync<ApproveSalaryRevisionEndpoint, ApproveSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Verify Database States
        var revision = await FindEntityAsync<SalaryRevision>(revisionId);
        revision.ShouldNotBeNull();
        revision.RevisionStatus.ShouldBe(RevisionStatus.Approved);

        var oldSalary = await FindEntityAsync<Salary>(oldSalaryId);
        oldSalary.ShouldNotBeNull();
        oldSalary.EffectiveTo.ShouldBe(new DateOnly(2025, 5, 31)); // Closed properly

        var newSalary = await ExecuteDbContextAsync(async db =>
                            await db.Salaries.FirstOrDefaultAsync(s
                                => s.EmployeeId == DefaultEmployeeId && s.EffectiveTo == null));
        newSalary.ShouldNotBeNull();
        newSalary.PreviousSalaryId.ShouldBe(oldSalaryId);
        newSalary.AnnualCtc.ShouldBe(150000m);
        newSalary.EffectiveFrom.ShouldBe(new(2025, 6, 1));
    }

    [Fact]
    public async Task ApproveSalaryRevision_TimelineOverlap_ReturnsConflict()
    {
        var revisionId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Salary active from Aug 2025
            db.Salaries.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    EffectiveFrom = new(2025, 8, 1), AnnualCtc = 100000m
                });

            // Pending revision starts in July 2025 (Conflict!)
            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 7, 1), PayoutMonth = new(2025, 7, 31),
                PreviousCtc = 100000m, RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Pending
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
            token = ConcurrencyTokenHelper.ToHeader(revision.xmin);
        });

        var req = new ApproveSalaryRevisionRequest { Id = revisionId, IfMatch = token };
        var client = await CreateApproverClientAsync(token);

        var (rsp, _) =
            await client.POSTAsync<ApproveSalaryRevisionEndpoint, ApproveSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("newer or conflicting active salary already exists");
    }
}