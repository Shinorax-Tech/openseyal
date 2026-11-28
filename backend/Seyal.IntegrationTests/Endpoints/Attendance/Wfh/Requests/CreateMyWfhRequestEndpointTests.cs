using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class CreateMyWfhRequestEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Theory, InlineData(true), InlineData(false)]
    public async Task CustomYearRequestSplitsAtResetAndCancellationRefundsOriginalPeriods(bool approval)
    {
        await SeedPolicyAsync(1, approval, WfhAllocationPeriod.Yearly, 4);
        var (response, request) = await CreateIdempotentClient()
                                      .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                          new()
                                          {
                                              StartDate = new(2027, 3, 31), EndDate = new(2027, 4, 1),
                                              Reason = "Annual boundary"
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        request.TotalDays.ShouldBe(2);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .OrderBy(b => b.PeriodStart).ToListAsync());
        balances.Select(b => b.PeriodStart).ShouldBe([new(2026, 4, 1), new(2027, 4, 1)]);
        balances.Select(b => b.PeriodEnd).ShouldBe([new(2027, 3, 31), new(2028, 3, 31)]);
        balances.All(b => b.PendingDays == (approval ? 1 : 0) && b.UsedDays == (approval ? 0 : 1)).ShouldBeTrue();
        (await ExecuteDbContextAsync(db => db.WfhRequestAllocations.AsNoTracking()
                                             .CountAsync(a => a.WfhRequestId == request.Id))).ShouldBe(2);

        // Cancellation releases captured allocations even if the configured reset month has changed.
        await ExecuteDbContextAsync(async db =>
        {
            var policy = await db.WfhPolicies.SingleAsync();
            policy.ResetMonth = 7;
            await db.SaveChangesAsync();
        });
        var (cancel, _) = await CreateIdempotentClient()
                              .POSTAsync<CancelMyWfhRequestEndpoint, WfhActionRequest, WfhRequestResponse>(
                                  new() { Id = request.Id, IfMatch = $"\"{await TokenAsync(request.Id)}\"" });
        cancel.StatusCode.ShouldBe(HttpStatusCode.OK);
        var refunded = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .OrderBy(b => b.PeriodStart).ToListAsync());
        refunded.Count.ShouldBe(2);
        refunded.Select(b => b.PeriodStart).ShouldBe(balances.Select(b => b.PeriodStart));
        refunded.All(b => b.UsedDays == 0 && b.PendingDays == 0).ShouldBeTrue();
    }

    [Fact]
    public async Task JanuaryDoesNotResetCustomYearQuota()
    {
        await SeedPolicyAsync(1, false, WfhAllocationPeriod.Yearly, 4);
        await SubmitAsync(new(2026, 12, 31));
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                    new()
                                    {
                                        StartDate = new(2027, 1, 1), EndDate = new(2027, 1, 1),
                                        Reason = "Same quota year"
                                    });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().ToListAsync());
        balances.Count.ShouldBe(1);
        balances.Single().PeriodStart.ShouldBe(new(2026, 4, 1));
        balances.Single().UsedDays.ShouldBe(1);
    }

    [Fact]
    public async Task FailureInSecondCustomYearRollsBackWholeRequest()
    {
        await SeedPolicyAsync(1, false, WfhAllocationPeriod.Yearly, 4);
        await SubmitAsync(new(2027, 4, 2));
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                    new()
                                    {
                                        StartDate = new(2027, 3, 31), EndDate = new(2027, 4, 1),
                                        Reason = "Unavailable second year"
                                    });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().ToListAsync());
        balances.Count.ShouldBe(1);
        balances.Single().PeriodStart.ShouldBe(new(2027, 4, 1));
        balances.Single().UsedDays.ShouldBe(1);
        (await ExecuteDbContextAsync(db => db.WfhRequests.AsNoTracking().CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task UpcomingAssignmentDoesNotHideGapAfterJoining()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(e => e.Assignments)
                                   .SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.JoinedAt = Today;
            employee.Assignments.Single().EffectiveFrom = Today.AddDays(1);
            await db.SaveChangesAsync();
        });
        await SeedPolicyAsync();
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, EmptyResponse>(
                                    new() { StartDate = Today.AddDays(1), EndDate = Today.AddDays(1), Reason = "Gap" });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain("valid employee assignment");
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task FutureHireCanSubmitForJoiningDay(bool approval)
    {
        var joinedAt = Today.AddDays(1);
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(e => e.Assignments)
                                   .SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.JoinedAt = joinedAt;
            employee.Assignments.Single().EffectiveFrom = joinedAt;
            await db.SaveChangesAsync();
        });
        await SeedPolicyAsync(4, approval);
        var (response, request) = await CreateIdempotentClient()
                                      .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                          new()
                                          {
                                              StartDate = joinedAt, EndDate = joinedAt, Reason = "First day remote"
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        request.BranchId.ShouldBe(DefaultBranchId);
        request.Status.ShouldBe(approval ? RequestStatus.Pending : RequestStatus.Approved);
        await ExecuteDbContextAsync(async db =>
        {
            var allocation = await db.RequestDayAllocations.AsNoTracking()
                                     .SingleAsync(a => a.WfhRequestId == request.Id);
            allocation.Date.ShouldBe(joinedAt);
            allocation.BranchId.ShouldBe(DefaultBranchId);
            var round = await db.ApprovalRounds.AsNoTracking().SingleAsync(r => r.WfhRequestId == request.Id);
            round.BranchId.ShouldBe(DefaultBranchId);
        });
    }

    [Fact]
    public async Task FutureHireCannotRequestBeforeJoining()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(e => e.Assignments)
                                   .SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.JoinedAt = Today.AddDays(1);
            employee.Assignments.Single().EffectiveFrom = employee.JoinedAt;
            await db.SaveChangesAsync();
        });
        await SeedPolicyAsync();
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, EmptyResponse>(
                                    new() { StartDate = Today, EndDate = Today, Reason = "Too early" });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AutoApprovedRequestChargesEachMonthAndAllowsPunchWithoutGps()
    {
        await SeedPolicyAsync(30, false);
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    FullDayHours = 8, HalfDayHours = 4, TrackingMode = LocationTrackingMode.AtPunch
                });
            await db.SaveChangesAsync();
        });
        var (response, request) = await CreateIdempotentClient()
                                      .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                          new()
                                          {
                                              StartDate = Today, EndDate = new(2026, 11, 2),
                                              Reason = "Remote assignment"
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        request.Status.ShouldBe(RequestStatus.Approved);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .OrderBy(b => b.PeriodStart).ToListAsync());
        balances.Count.ShouldBe(2);
        balances[0].PeriodStart.ShouldBe(new(2026, 10, 1));
        balances[1].PeriodStart.ShouldBe(new(2026, 11, 1));
        balances[1].UsedDays.ShouldBe(1);

        var (punchResponse, punch) = await CreateIdempotentClient()
                                         .POSTAsync<ClockInEndpoint, ClockInRequest, ClockInResponse>(new());
        punchResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        punch.Status.ShouldBe(AttendanceStatus.WorkFromHome);
    }

    [Fact]
    public async Task YearlyRequestAcrossJanuaryChargesBothYears()
    {
        await SeedPolicyAsync(2, false, WfhAllocationPeriod.Yearly);
        var (response, request) = await CreateIdempotentClient()
                                      .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                          new()
                                          {
                                              StartDate = new(2026, 12, 31), EndDate = new(2027, 1, 1),
                                              Reason = "Remote assignment"
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        request.TotalDays.ShouldBe(2);
        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .OrderBy(b => b.PeriodStart).ToListAsync());
        balances.Select(b => b.PeriodStart).ShouldBe([new(2026, 1, 1), new(2027, 1, 1)]);
        balances.All(b => b.UsedDays == 1).ShouldBeTrue();
    }

    [Fact]
    public async Task ConsecutiveLimitCountsPriorWorkingDaysAcrossWeekend()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    IsEnabled = true,
                    AllottedDays = 10,
                    AllowConsecutiveDaysLimit = 2,
                    RequireManagerApproval = true
                });
            var balance = new WfhBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Period = WfhAllocationPeriod.Monthly,
                PeriodStart = new(2026, 10, 1),
                PeriodEnd = new(2026, 10, 31),
                AllottedDays = 10,
                PendingDays = 2
            };
            var prior = new WfhRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = new(2026, 10, 8),
                EndDate = new(2026, 10, 9),
                TotalDays = 2,
                Reason = "Remote assignment",
                Status = RequestStatus.Pending
            };
            prior.Allocations.Add(new() { OrganizationId = DefaultOrganizationId, Balance = balance, Days = 2 });
            db.WfhRequests.Add(prior);
            await db.SaveChangesAsync();
        });

        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                    new()
                                    {
                                        StartDate = new(2026, 10, 12),
                                        EndDate = new(2026, 10, 12),
                                        Reason = "Remote assignment"
                                    });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task MinimumNoticeFailureIsBadRequest()
    {
        var policy = await SeedPolicyAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var stored = await db.WfhPolicies.SingleAsync(p => p.Id == policy.Id);
            stored.MinimumNoticeDays = 2;
            await db.SaveChangesAsync();
        });

        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                                    new()
                                    {
                                        StartDate = Today,
                                        EndDate = Today,
                                        Reason = "Remote assignment"
                                    });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task EnsuringBalanceDoesNotRewriteHistoricalAllotment()
    {
        var policy = await SeedPolicyAsync(2);
        await ExecuteDbContextAsync(async db =>
        {
            var historical = new WfhBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Period = WfhAllocationPeriod.Monthly,
                PeriodStart = new(2026, 1, 1),
                PeriodEnd = new(2026, 1, 31),
                AllottedDays = 4,
                UsedDays = 3
            };
            var current = new WfhBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Period = WfhAllocationPeriod.Monthly,
                PeriodStart = new(2026, 10, 1),
                PeriodEnd = new(2026, 10, 31),
                AllottedDays = 4
            };
            db.WfhBalances.AddRange(historical, current);
            await db.SaveChangesAsync();

            await WfhRules.EnsureBalanceAsync(
                db,
                DefaultOrganizationId,
                DefaultEmployeeId,
                policy,
                new(2026, 1, 12),
                Today,
                CancellationToken.None);
            await WfhRules.EnsureBalanceAsync(
                db,
                DefaultOrganizationId,
                DefaultEmployeeId,
                policy,
                Today,
                Today,
                CancellationToken.None);
            await db.SaveChangesAsync();
        });

        var balances = await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking()
                                                           .Where(b => b.EmployeeId == DefaultEmployeeId)
                                                           .ToDictionaryAsync(b => b.PeriodStart));
        balances[new(2026, 1, 1)].AllottedDays.ShouldBe(4);
        balances[new(2026, 1, 1)].UsedDays.ShouldBe(3);
        balances[new(2026, 10, 1)].AllottedDays.ShouldBe(2);
    }
}