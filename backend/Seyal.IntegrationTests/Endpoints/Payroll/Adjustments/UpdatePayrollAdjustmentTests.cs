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

public class UpdatePayrollAdjustmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdatePayrollAdjustment_ValidRequest_Succeeds()
    {
        var adjustmentId = Guid.Empty;
        var token = string.Empty;
        var componentId = Guid.Empty;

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
                Amount = 500m, Reason = "Original", PayPeriodStart = new(2025, 10, 1),
                AttributionDate = new(2025, 10, 31), PayPeriodEnd = new(2025, 10, 31)
            };
            db.PayrollAdjustments.Add(adjustment);
            await db.SaveChangesAsync();

            adjustmentId = adjustment.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(adjustment.xmin);
        });

        var client = CreateIdempotentClient(token);
        var req = new UpdatePayrollAdjustmentRequest
        {
            Id = adjustmentId, IfMatch = token, EmployeeId = DefaultEmployeeId, ComponentId = componentId,
            AdjustmentType = PayslipLineItemType.Earning,
            Amount = 1000m, Reason = "Updated", PayPeriodStart = new(2025, 10, 1),
            AttributionDate = new(2025, 10, 31), PayPeriodEnd = new(2025, 10, 31)
        };

        var (rsp, _) =
            await client
                .PATCHAsync<UpdatePayrollAdjustmentEndpoint, UpdatePayrollAdjustmentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updated = await FindEntityAsync<PayrollAdjustment>(adjustmentId);
        updated.ShouldNotBeNull();
        updated.Amount.ShouldBe(1000m);
        updated.Reason.ShouldBe("Updated");
    }

    [Fact]
    public async Task UpdatePayrollAdjustment_PeriodLockedByPayslip_ReturnsConflict()
    {
        var adjustmentId = Guid.Empty;
        var token = string.Empty;
        var componentId = Guid.Empty;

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
                Amount = 500m, Reason = "To be locked", PayPeriodStart = new(2025, 11, 1),
                AttributionDate = new(2025, 11, 30), PayPeriodEnd = new(2025, 11, 30)
            };
            db.PayrollAdjustments.Add(adjustment);

            var payslip = new PaySlip
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
                Status = PayslipStatus.Paid, // Locks the period
                PayPeriodStart = new(2025, 11, 1), PayPeriodEnd = new(2025, 11, 30)
            };
            db.PaySlips.Add(payslip);

            await db.SaveChangesAsync();
            adjustmentId = adjustment.Id;
            componentId = component.Id;
            token = ConcurrencyTokenHelper.ToHeader(adjustment.xmin);
        });

        var client = CreateIdempotentClient(token);
        var req = new UpdatePayrollAdjustmentRequest
        {
            Id = adjustmentId, IfMatch = token, EmployeeId = DefaultEmployeeId, ComponentId = componentId,
            AdjustmentType = PayslipLineItemType.Earning,
            Amount = 900m, Reason = "Fails", PayPeriodStart = new(2025, 11, 1),
            AttributionDate = new(2025, 11, 30), PayPeriodEnd = new(2025, 11, 30)
        };

        var (rsp, _) =
            await client
                .PATCHAsync<UpdatePayrollAdjustmentEndpoint, UpdatePayrollAdjustmentRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("linked to a finalized payroll run");
    }
}