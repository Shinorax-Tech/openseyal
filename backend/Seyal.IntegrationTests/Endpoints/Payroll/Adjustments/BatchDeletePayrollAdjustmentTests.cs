using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Adjustments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Adjustments;

public class BatchDeletePayrollAdjustmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeletePayrollAdjustment_MixedSuccess_ReturnsPartialSuccess()
    {
        var validAdjId = Guid.Empty;
        var lockedAdjId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Comp_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var salary = new Salary
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = new(2024, 1, 1),
                AnnualCtc = 100000m
            };
            db.Salaries.Add(salary);

            var validAdj = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning, Amount = 100m,
                PayPeriodStart = new(2025, 3, 1), AttributionDate = new(2025, 3, 31), PayPeriodEnd = new(2025, 3, 31)
            };
            var lockedAdj = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning, Amount = 200m,
                PayPeriodStart = new(2025, 4, 1), AttributionDate = new(2025, 4, 30), PayPeriodEnd = new(2025, 4, 30)
            };
            await db.PayrollAdjustments.AddRangeAsync(validAdj, lockedAdj);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                Status = PayslipStatus.Generated,
                PayPeriodStart = new(2025, 4, 1), PayPeriodEnd = new(2025, 4, 30)
            };
            db.PaySlips.Add(payslip);

            await db.SaveChangesAsync();

            validAdjId = validAdj.Id;
            lockedAdjId = lockedAdj.Id;
        });

        var req = new BatchDeletePayrollAdjustmentRequest
        {
            Items =
            [
                new() { Id = validAdjId, IfMatch = await GetConcurrencyTokenAsync<PayrollAdjustment>(validAdjId) },
                new() { Id = lockedAdjId, IfMatch = await GetConcurrencyTokenAsync<PayrollAdjustment>(lockedAdjId) },
                new() { Id = Guid.NewGuid(), IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<BatchDeletePayrollAdjustmentEndpoint, BatchDeletePayrollAdjustmentRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.First().Id.ShouldBe(validAdjId);

        var lockedFailure = res.Failed.First(f => f.Index == 1);
        lockedFailure.Status.ShouldBe(409);
        lockedFailure.Errors["Period"][0].ShouldContain("finalized payroll run");

        var notFoundFailure = res.Failed.First(f => f.Index == 2);
        notFoundFailure.Status.ShouldBe(404);

        var deleted = await FindEntityAsync<PayrollAdjustment>(validAdjId);
        deleted.ShouldBeNull();
    }
}