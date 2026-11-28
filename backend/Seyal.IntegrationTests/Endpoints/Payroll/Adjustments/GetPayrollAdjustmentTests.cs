using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Adjustments;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Adjustments;

public class GetPayrollAdjustmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(CurrencyCode.INR), InlineData(CurrencyCode.USD), InlineData(null)]
    public async Task GetPayrollAdjustment_WithGlobalPermissions_Succeeds(CurrencyCode? currency)
    {
        var adjustmentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = currency;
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
                Amount = 1500m, Reason = "Global View", PayPeriodStart = new(2025, 5, 1),
                AttributionDate = new(2025, 5, 31), PayPeriodEnd = new(2025, 5, 31)
            };
            db.PayrollAdjustments.Add(adjustment);
            await db.SaveChangesAsync();

            adjustmentId = adjustment.Id;
        });

        var client = CreateClient();
        var (rsp, res) =
            await client.GETAsync<GetPayrollAdjustmentEndpoint, GetPayrollAdjustmentRequest, PayrollAdjustmentResponse>(
                new() { Id = adjustmentId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Currency.ShouldBe(currency ?? CurrencyCode.XXX);
        res.Id.ShouldBe(adjustmentId);
        res.Amount.ShouldBe(1500m);

        var (listRsp, list) =
            await client
                .GETAsync<GetPayrollAdjustmentsEndpoint, GetPayrollAdjustmentsRequest,
                    Paging<PayrollAdjustmentResponse>>(new() { Filter = $"Id={adjustmentId}" });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Count.ShouldBe(1);
        list.Data.Single().Currency.ShouldBe(currency ?? CurrencyCode.XXX);
    }

    [Fact]
    public async Task GetPayrollAdjustment_DeletedAndFinalized_VisibleToScopedManagerWithOptIn()
    {
        var adjustment = await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Historical bonus",
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);
            var adjustment = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning, Amount = 100m,
                AttributionDate = new(2025, 5, 31), PayPeriodStart = new(2025, 5, 1),
                PayPeriodEnd = new(2025, 5, 31), DeletedAt = DateTime.UtcNow
            };
            db.PayrollAdjustments.Add(adjustment);
            db.PaySlips.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Salary = new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                        EffectiveFrom = new(2025, 1, 1)
                    },
                    Status = PayslipStatus.Paid, PayPeriodStart = new(2025, 5, 1), PayPeriodEnd = new(2025, 5, 31)
                });
            await db.SaveChangesAsync();

            return adjustment;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.PayrollManage);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(AppPermissions.PayrollManage, false, [DefaultBranchId])
                    }));
        });

        var (hidden, _) = await client
                              .GETAsync<GetPayrollAdjustmentEndpoint, GetPayrollAdjustmentRequest, EmptyResponse>(
                                  new() { Id = adjustment.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var (visible, detail) = await client
                                    .GETAsync<GetPayrollAdjustmentEndpoint, GetPayrollAdjustmentRequest,
                                        PayrollAdjustmentResponse>(new() { Id = adjustment.Id, IncludeDeleted = true });
        visible.StatusCode.ShouldBe(HttpStatusCode.OK);
        detail.Id.ShouldBe(adjustment.Id);
        detail.DeletedAt.ShouldNotBeNull();
        detail.IsLocked.ShouldBeTrue();

        var (listed, list) = await client
                                 .GETAsync<GetPayrollAdjustmentsEndpoint, GetPayrollAdjustmentsRequest,
                                     Paging<PayrollAdjustmentResponse>>(
                                     new() { IncludeDeleted = true, Filter = $"Id={adjustment.Id},IsLocked=true" });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        list.Data.Single().Id.ShouldBe(adjustment.Id);
    }

    [Fact]
    public async Task GetPayrollAdjustment_SelfView_Succeeds()
    {
        var adjustmentId = Guid.Empty;
        var customUserId = Guid.NewGuid();
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId, Id = customUserId,
                Email = $"self_adj_{customUserId:N}@test.com", ClerkId = customUserId.ToString()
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

            var adjustment = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId, EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning,
                Amount = 2000m, Reason = "Self View", PayPeriodStart = new(2025, 6, 1),
                AttributionDate = new(2025, 6, 30), PayPeriodEnd = new(2025, 6, 30)
            };
            db.PayrollAdjustments.Add(adjustment);
            await db.SaveChangesAsync();

            adjustmentId = adjustment.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", customUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", customEmpId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); // Remove global read
        });

        var (rsp, res) =
            await client.GETAsync<GetPayrollAdjustmentEndpoint, GetPayrollAdjustmentRequest, PayrollAdjustmentResponse>(
                new() { Id = adjustmentId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(adjustmentId);
    }

    [Fact]
    public async Task GetPayrollAdjustment_WithoutPermissions_ReturnsNotFound()
    {
        var adjustmentId = Guid.Empty;
        var otherUserId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user1 = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"u1_adj_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            var emp1 = new Employee
            {
                Id = Guid.NewGuid(),
                OrganizationId = DefaultOrganizationId,
                UserId = user1.Id,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };

            var user2 = new User
            {
                OrganizationId = DefaultOrganizationId, Id = otherUserId, Email = $"u2_adj_{otherUserId:N}@test.com",
                ClerkId = otherUserId.ToString()
            };
            var emp2 = new Employee
            {
                Id = Guid.NewGuid(),
                OrganizationId = DefaultOrganizationId,
                UserId = user2.Id,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };

            await db.Users.AddRangeAsync(user1, user2);
            await db.Employees.AddRangeAsync(emp1, emp2);

            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Comp_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var adjustment = new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = emp1.Id, EarningComponentId = component.Id,
                AdjustmentType = PayslipLineItemType.Earning,
                Amount = 1000m, Reason = "Target Adj", PayPeriodStart = new(2025, 1, 1),
                AttributionDate = new(2025, 1, 31), PayPeriodEnd = new(2025, 1, 31)
            };
            db.PayrollAdjustments.Add(adjustment);
            await db.SaveChangesAsync();

            adjustmentId = adjustment.Id;
        });

        // Use client as User 2 trying to read User 1's adjustment without global perms
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", otherUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var (rsp, _) =
            await client.GETAsync<GetPayrollAdjustmentEndpoint, GetPayrollAdjustmentRequest, EmptyResponse>(
                new() { Id = adjustmentId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}