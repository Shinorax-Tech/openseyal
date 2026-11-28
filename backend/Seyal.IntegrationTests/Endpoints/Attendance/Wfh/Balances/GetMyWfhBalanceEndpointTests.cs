using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class GetMyWfhBalanceEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ProvisionsCurrentBalance()
    {
        await SeedPolicyAsync();
        var (response, balance) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        balance.PeriodStart.ShouldBe(new(2026, 10, 1));
        balance.AvailableDays.ShouldBe(4);
        response.Headers.ETag?.Tag.ShouldBe($"\"{balance.ConcurrencyToken}\"");
    }

    [Fact]
    public async Task ReflectsUpdatedPolicyQuotaForExistingBalance()
    {
        await SeedPolicyAsync(8);
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Period = WfhAllocationPeriod.Monthly,
                    PeriodStart = new(2026, 10, 1),
                    PeriodEnd = new(2026, 10, 31),
                    AllottedDays = 4,
                    UsedDays = 1
                });
            await db.SaveChangesAsync();
        });

        var (response, balance) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        balance.AllottedDays.ShouldBe(8);
        balance.UsedDays.ShouldBe(1);
        balance.AvailableDays.ShouldBe(7);
    }
}