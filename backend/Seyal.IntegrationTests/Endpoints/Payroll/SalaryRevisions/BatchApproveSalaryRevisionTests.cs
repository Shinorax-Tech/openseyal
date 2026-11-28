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

public class BatchApproveSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchApproveSalaryRevision_MixedScenarios_ReturnsPartialSuccess()
    {
        var validRevId = Guid.Empty;
        var validToken = string.Empty;

        var approvedRevId = Guid.Empty;
        var approvedToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            db.Salaries.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    EffectiveFrom = new(2024, 1, 1), AnnualCtc = 100000m
                });

            var validRev = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Pending,
                Components =
                [
                    new()
                    {
                        ComponentId = component.Id, ComponentType = PayslipLineItemType.Earning,
                        CalculationType = ComponentValueType.FlatAmount, Value = 75000m
                    }
                ]
            };
            var approvedRev = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 7, 1), PayoutMonth = new(2025, 7, 31),
                RevisedCtc = 160000m, RevisionStatus = RevisionStatus.Approved
            };

            db.SalaryRevisions.AddRange(validRev, approvedRev);
            await db.SaveChangesAsync();

            validRevId = validRev.Id;
            validToken = ConcurrencyTokenHelper.ToHeader(validRev.xmin);
            approvedRevId = approvedRev.Id;
            approvedToken = ConcurrencyTokenHelper.ToHeader(approvedRev.xmin);
        });

        var req = new BatchApproveSalaryRevisionRequest
        {
            Items =
            [
                new() { Id = validRevId, IfMatch = validToken },
                new() { Id = approvedRevId, IfMatch = approvedToken },
                new() { Id = Guid.NewGuid(), IfMatch = "\"999\"" } // Not found
            ]
        };

        var client = await CreateApproverClientAsync();
        var (rsp, res) =
            await client
                .POSTAsync<BatchApproveSalaryRevisionEndpoint, BatchApproveSalaryRevisionRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.First().Id.ShouldBe(validRevId);

        var approvedFailure = res.Failed.First(f => f.Index == 1);
        approvedFailure.Status.ShouldBe(409);

        var notFoundFailure = res.Failed.First(f => f.Index == 2);
        notFoundFailure.Status.ShouldBe(404);
    }
}