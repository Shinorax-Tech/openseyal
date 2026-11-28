using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Adjustments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Adjustments;

public class DeletePayrollAdjustmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeletePayrollAdjustment_ValidId_DeletesSuccessfully()
    {
        var adjustmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Comp_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var adjustment = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning,
                Amount = 500m, Reason = "To Delete", PayPeriodStart = new(2025, 8, 1),
                AttributionDate = new(2025, 8, 31), PayPeriodEnd = new(2025, 8, 31)
            };
            db.PayrollAdjustments.Add(adjustment);
            await db.SaveChangesAsync();

            adjustmentId = adjustment.Id;
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<PayrollAdjustment>(adjustmentId));
        var req = new DeletePayrollAdjustmentRequest { Id = adjustmentId };

        var (rsp, _) =
            await client
                .DELETEAsync<DeletePayrollAdjustmentEndpoint, DeletePayrollAdjustmentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await FindEntityAsync<PayrollAdjustment>(adjustmentId);
        deleted.ShouldBeNull();
    }

    [Fact]
    public async Task DeletePayrollAdjustment_LinkedToFinalizedPayslip_ReturnsConflict()
    {
        var adjustmentId = Guid.Empty;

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

            var adjustment = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning,
                Amount = 500m, Reason = "Locked Adjustment", PayPeriodStart = new(2025, 9, 1),
                AttributionDate = new(2025, 9, 30), PayPeriodEnd = new(2025, 9, 30)
            };
            db.PayrollAdjustments.Add(adjustment);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                Status = PayslipStatus.Generated, // This locks the period
                PayPeriodStart = new(2025, 9, 1), PayPeriodEnd = new(2025, 9, 30)
            };
            db.PaySlips.Add(payslip);

            await db.SaveChangesAsync();
            adjustmentId = adjustment.Id;
        });

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<PayrollAdjustment>(adjustmentId));
        var req = new DeletePayrollAdjustmentRequest { Id = adjustmentId };

        var (rsp, _) =
            await client
                .DELETEAsync<DeletePayrollAdjustmentEndpoint, DeletePayrollAdjustmentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("linked to a finalized payroll run");
    }
}