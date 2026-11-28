using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Balances;

public class GetMyBalancesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyBalances_ReturnsAllTypes_DefaultsToZeroForMissing()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var balance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Sick,
                Balance = 8.5m,
                PendingDays = 2.5m
            };
            db.LeaveBalances.Add(balance);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetMyBalancesEndpoint, List<LeaveBalanceResponse>>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        var expectedCount = Enum.GetValues<LeaveType>().Length;
        res.Count.ShouldBe(expectedCount);

        var sickBalance = res.First(b => b.LeaveType == LeaveType.Sick);
        sickBalance.AccruedBalance.ShouldBe(8.5m);
        sickBalance.PendingDays.ShouldBe(2.5m);
        sickBalance.AvailableBalance.ShouldBe(6m);

        var casualBalance = res.First(b => b.LeaveType == LeaveType.Casual);
        casualBalance.AccruedBalance.ShouldBe(0m);
        casualBalance.PendingDays.ShouldBe(0m);
        casualBalance.AvailableBalance.ShouldBe(0m);
    }
}