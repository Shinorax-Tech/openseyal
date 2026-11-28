using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Balances;

public class GetBalanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetBalance_WithGlobalPermission_ReturnsSuccessfully()
    {
        var balanceId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Flexible,
                Balance = 10.5m,
                PendingDays = 3m
            };
            db.LeaveBalances.Add(balance);
            await db.SaveChangesAsync();
            balanceId = balance.Id;
        });

        var req = new GetBalanceRequest { Id = balanceId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetBalanceEndpoint, GetBalanceRequest, EmployeeBalanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(balanceId);
        res.AccruedBalance.ShouldBe(10.5m);
        res.PendingDays.ShouldBe(3m);
        res.AvailableBalance.ShouldBe(7.5m);
        res.LeaveType.ShouldBe(LeaveType.Flexible);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
    }

    [Fact]
    public async Task GetBalance_AsSelfWithoutGlobalPermission_ReturnsSuccessfully()
    {
        var balanceId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Sick,
                Balance = 4m
            };
            db.LeaveBalances.Add(balance);
            await db.SaveChangesAsync();
            balanceId = balance.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var req = new GetBalanceRequest { Id = balanceId };

        var (rsp, res) = await client.GETAsync<GetBalanceEndpoint, GetBalanceRequest, EmployeeBalanceResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(balanceId);
    }

    [Fact]
    public async Task GetBalance_UnrelatedEmployeeWithoutGlobalPermission_ReturnsNotFound()
    {
        var balanceId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Create target unrelated employee explicitly (same organization context)
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"t_{targetUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var targetEmp = new Employee
            {
                UserId = targetUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(targetEmp);

            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = targetEmp.Id,
                LeaveType = LeaveType.Casual,
                Balance = 2m
            };
            db.LeaveBalances.Add(balance);
            await db.SaveChangesAsync();
            balanceId = balance.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var req = new GetBalanceRequest { Id = balanceId };

        var (rsp, _) = await client.GETAsync<GetBalanceEndpoint, GetBalanceRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}