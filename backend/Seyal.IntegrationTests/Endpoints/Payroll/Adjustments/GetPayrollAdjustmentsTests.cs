using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Adjustments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Adjustments;

public class GetPayrollAdjustmentsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPayrollAdjustments_Filtering_Succeeds()
    {
        var uniqueReason = $"Reason_{Guid.NewGuid():N}";
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.INR;
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"l_adj_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = customEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Comp_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            await db.PayrollAdjustments.AddRangeAsync(
                new PayrollAdjustment
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, EarningComponentId = component.Id,
                    AdjustmentType = PayslipLineItemType.Earning,
                    Amount = 100m, Reason = uniqueReason, PayPeriodStart = new(2025, 1, 1),
                    AttributionDate = new(2025, 1, 31), PayPeriodEnd = new(2025, 1, 31)
                },
                new PayrollAdjustment
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, EarningComponentId = component.Id,
                    AdjustmentType = PayslipLineItemType.Earning,
                    Amount = 200m, Reason = "Ignore Me", PayPeriodStart = new(2025, 1, 1),
                    AttributionDate = new(2025, 1, 31), PayPeriodEnd = new(2025, 1, 31)
                });
            await db.SaveChangesAsync();
        });

        var req = new GetPayrollAdjustmentsRequest { Filter = $"Reason={uniqueReason}" };

        var client = CreateClient();
        var (rsp, res) =
            await client
                .GETAsync<GetPayrollAdjustmentsEndpoint, GetPayrollAdjustmentsRequest,
                    Paging<PayrollAdjustmentResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldAllBe(p => p.Currency == CurrencyCode.INR);
        res.Data.Count().ShouldBe(1);
        res.Data.First().Amount.ShouldBe(100m);
        res.Data.First().Reason.ShouldBe(uniqueReason);
    }
}