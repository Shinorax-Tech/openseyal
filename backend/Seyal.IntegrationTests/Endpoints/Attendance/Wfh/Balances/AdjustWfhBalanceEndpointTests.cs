using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class AdjustWfhBalanceEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task CustomYearRolloverPreservesBookingsWithoutCarryingAdjustmentsOrAcceptingOldTokens()
    {
        await SeedPolicyAsync(period: WfhAllocationPeriod.Yearly, resetMonth: 11);
        var (adjust, oldRow) = await CreateIdempotentClient(await BalanceTokenAsync())
                                   .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                       WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 2 });
        adjust.StatusCode.ShouldBe(HttpStatusCode.OK);
        oldRow.PeriodStart.ShouldBe(new DateOnly(2025, 11, 1));
        await SubmitAsync(new(2026, 11, 2));

        var clock = new Mock<TimeProvider>();
        clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        var (_, mine) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();
        mine.PeriodStart.ShouldBe(new(2026, 11, 1));
        mine.PeriodEnd.ShouldBe(new(2027, 10, 31));
        mine.AdjustmentDays.ShouldBe(0);
        mine.PendingDays.ShouldBe(1);
        mine.AvailableDays.ShouldBe(3);
        var (stale, _) = await CreateIdempotentClient(oldRow.AdjustmentToken)
                             .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                                 new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var (fresh, newRow) = await CreateIdempotentClient(await BalanceTokenAsync())
                                  .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                      WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        fresh.StatusCode.ShouldBe(HttpStatusCode.OK);
        newRow.PendingDays.ShouldBe(1);
        newRow.AdjustmentDays.ShouldBe(1);
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                             .SingleAsync(b => b.Id == oldRow.BalanceId))).AdjustmentDays.ShouldBe(2);
    }

    [Theory, InlineData(WfhAllocationPeriod.Monthly, 1), InlineData(WfhAllocationPeriod.Monthly, 4),
     InlineData(WfhAllocationPeriod.Yearly, 1), InlineData(WfhAllocationPeriod.Yearly, 4)]
    public async Task AdjustmentSurvivesPolicySynchronizationAndRequestUsage(WfhAllocationPeriod period, int resetMonth)
    {
        var policy = await SeedPolicyAsync(period: period, resetMonth: resetMonth);
        var client = CreateIdempotentClient(await BalanceTokenAsync());
        var input = new AdjustWfhBalanceRequest { EmployeeId = DefaultEmployeeId, Days = 2.5m };
        var (response, balance) = await client
                                      .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                          WfhBalanceDirectoryResponse>(input);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        balance.AdjustmentDays.ShouldBe(2.5m);
        balance.AvailableDays.ShouldBe(6.5m);
        balance.AdjustmentToken.ShouldNotBeNullOrEmpty();

        // A retry of the same action must not apply the delta twice.
        var (replay, replayBalance) = await client
                                          .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                              WfhBalanceDirectoryResponse>(input);
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        replayBalance.AdjustmentDays.ShouldBe(2.5m);

        await ExecuteDbContextAsync(async db =>
        {
            var stored = await db.WfhPolicies.SingleAsync(p => p.Id == policy.Id);
            stored.AllottedDays = 8;
            await db.SaveChangesAsync();
        });
        await SubmitAsync();
        var (_, mine) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();
        mine.AllottedDays.ShouldBe(8);
        mine.AdjustmentDays.ShouldBe(2.5m);
        mine.PendingDays.ShouldBe(1);
        mine.AvailableDays.ShouldBe(9.5m);
        var (_, page) = await CreateClient()
                            .GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                                Paging<WfhBalanceDirectoryResponse>>(new());
        page.Data.Single(e => e.EmployeeId == DefaultEmployeeId).AvailableDays.ShouldBe(9.5m);
        var storedBalance = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().SingleAsync());
        storedBalance.AdjustmentDays.ShouldBe(2.5m);
    }

    [Theory, InlineData(RequestStatus.Pending), InlineData(RequestStatus.Approved)]
    public async Task DebitPreservesUsedAndPendingDaysAndRejectsOverdraw(RequestStatus status)
    {
        await SeedPolicyAsync();
        await SeedRequestAsync(status);
        var token = await BalanceTokenAsync();
        var (response, balance) = await CreateIdempotentClient(token)
                                      .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                          WfhBalanceDirectoryResponse>(
                                          new() { EmployeeId = DefaultEmployeeId, Days = -3 });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        balance.AvailableDays.ShouldBe(0);
        balance.PendingDays.ShouldBe(status == RequestStatus.Pending ? 1 : 0);
        balance.UsedDays.ShouldBe(status == RequestStatus.Approved ? 1 : 0);
        var (overdraw, _) = await CreateIdempotentClient(balance.AdjustmentToken)
                                .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                    WfhBalanceDirectoryResponse>(
                                    new() { EmployeeId = DefaultEmployeeId, Days = -0.5m });
        overdraw.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var stored = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().SingleAsync());
        stored.AdjustmentDays.ShouldBe(-3);
    }

    [Theory, InlineData(null, HttpStatusCode.BadRequest), InlineData("invalid", HttpStatusCode.PreconditionFailed),
     InlineData("1", HttpStatusCode.PreconditionFailed)]
    public async Task ExistingBalanceRequiresCurrentVersion(string? token, HttpStatusCode expected)
    {
        await SeedPolicyAsync();
        await SeedRequestAsync();
        var (response, _) = await CreateIdempotentClient(token)
                                .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                    WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task MissingPolicyAndZeroDeltaAreRejected()
    {
        var (missing, _) = await CreateIdempotentClient("old-token")
                               .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                   WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        missing.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await SeedPolicyAsync();
        var (zero, _) = await CreateIdempotentClient()
                            .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                                new() { EmployeeId = DefaultEmployeeId, Days = 0 });
        zero.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AttendanceReadDoesNotGrantAdjustmentPermission()
    {
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceRead);
        var (response, _) = await client
                                .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                    WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task EmployeeOutsideManagementScopeIsHidden()
    {
        var client = CreateIdempotentClient("old-token");
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.AttendanceManage, false, [Guid.NewGuid()]) }));
        var (response, _) = await client
                                .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                    WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task VirtualBalanceRequiresTokenAndFailedDebitDoesNotMaterializeIt()
    {
        await SeedPolicyAsync();
        var (missing, _) = await CreateIdempotentClient()
                               .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                   WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        missing.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var (overdraw, _) = await CreateIdempotentClient(await BalanceTokenAsync())
                                .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                    WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = -5 });
        overdraw.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData("policy"), InlineData("creation"), InlineData("period")]
    public async Task StaleVirtualSnapshotCannotAdjustAnotherState(string change)
    {
        await SeedPolicyAsync();
        var token = await BalanceTokenAsync();

        if (change == "policy")
        {
            await ExecuteDbContextAsync(async db =>
            {
                var policy = await db.WfhPolicies.SingleAsync();
                policy.AllottedDays = 8;
                await db.SaveChangesAsync();
            });
        }
        else if (change == "creation")
            await SubmitAsync();
        else
        {
            var clock = new Mock<TimeProvider>();
            clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
            SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        }
        var (response, _) = await CreateIdempotentClient(token)
                                .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                    WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                             .Where(b => b.AdjustmentDays != 0).CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task ConcurrentVirtualAdjustmentsApplyExactlyOnce()
    {
        await SeedPolicyAsync();
        var token = await BalanceTokenAsync();
        var first = CreateIdempotentClient(token);
        var second = CreateIdempotentClient(token);
        var results = await Task.WhenAll(
                          first.POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                              WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 }),
                          second
                              .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                  WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 }));
        results.Select(r =>
               {
                   var (response, _) = r;

                   return response.StatusCode;
               }).OrderBy(c => c)
               .ShouldBe([HttpStatusCode.OK, HttpStatusCode.PreconditionFailed]);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().ToListAsync());
        balances.Count.ShouldBe(1);
        balances.Single().AdjustmentDays.ShouldBe(1);
    }

    [Fact]
    public async Task StoredSnapshotBecomesStaleAfterAdjustmentAndNewTokenWorks()
    {
        await SeedPolicyAsync();
        await SeedRequestAsync();
        var token = await BalanceTokenAsync();
        var (response, row) = await CreateIdempotentClient(token)
                                  .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                      WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        row.AdjustmentToken.ShouldNotBe(token);
        var (stale, _) = await CreateIdempotentClient(token)
                             .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                                 new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var (fresh, updated) = await CreateIdempotentClient(row.AdjustmentToken)
                                   .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                       WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = 1 });
        fresh.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.AdjustmentDays.ShouldBe(2);
    }

    [Fact]
    public async Task DeductionUsesEffectivePolicyAllotmentAndRejectsExtraDecimalPlaces()
    {
        await SeedPolicyAsync(8);
        await SeedRequestAsync(); // Stored allotment is still 4 with one pending day.
        var token = await BalanceTokenAsync();
        var (invalid, _) = await CreateIdempotentClient(token)
                               .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                   WfhBalanceDirectoryResponse>(
                                   new() { EmployeeId = DefaultEmployeeId, Days = 0.001m });
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var (response, row) = await CreateIdempotentClient(token)
                                  .POSTAsync<AdjustWfhBalanceEndpoint, AdjustWfhBalanceRequest,
                                      WfhBalanceDirectoryResponse>(new() { EmployeeId = DefaultEmployeeId, Days = -7 });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        row.AllottedDays.ShouldBe(8);
        row.AvailableDays.ShouldBe(0);
        row.PendingDays.ShouldBe(1);
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().Select(b => b.AllottedDays).SingleAsync()))
            .ShouldBe(8);
    }

    private async Task<string> BalanceTokenAsync()
    {
        var (response, row) = await CreateClient()
                                  .GETAsync<GetWfhBalanceEndpoint, GetWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                                      new() { EmployeeId = DefaultEmployeeId });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return row.AdjustmentToken!;
    }
}