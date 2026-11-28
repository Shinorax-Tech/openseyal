using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.Common.Lookups;
using Seyal.Features.Common.Schema;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class GetWfhBalanceEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Theory, InlineData(3, 31, 2025), InlineData(4, 1, 2026), InlineData(12, 31, 2026)]
    public async Task CustomYearMatchesSelfServiceDirectoryAndGridify(int month, int day, int startYear)
    {
        await SeedPolicyAsync(24, period: WfhAllocationPeriod.Yearly, resetMonth: 4);
        SetClock(new(2026, month, day, 9, 0, 0, TimeSpan.Zero));
        var row = await GetRowAsync();
        row.PeriodStart.ShouldBe(new DateOnly(startYear, 4, 1));
        row.PeriodEnd.ShouldBe(new DateOnly(startYear + 1, 3, 31));
        row.AvailableDays.ShouldBe(24);
        var (response, mine) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        mine.PeriodStart.ShouldBe(row.PeriodStart!.Value);
        mine.PeriodEnd.ShouldBe(row.PeriodEnd!.Value);
        var (_, page) = await CreateClient()
                            .GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                                Paging<WfhBalanceDirectoryResponse>>(
                                new() { Filter = $"employeeId={DefaultEmployeeId},periodStart={startYear}-04-01" });
        page.Count.ShouldBe(1);
        page.Data.Single().ShouldBeEquivalentTo(row);
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData("Pacific/Kiritimati", 2027), InlineData("America/Los_Angeles", 2026)]
    public async Task CustomYearRolloverUsesBranchLocalMidnight(string timezone, int startYear)
    {
        await SeedPolicyAsync(period: WfhAllocationPeriod.Yearly, resetMonth: 4);
        SetClock(new(2027, 3, 31, 12, 30, 0, TimeSpan.Zero));
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Timezone = timezone;
            await db.SaveChangesAsync();
        });
        var row = await GetRowAsync();
        row.PeriodStart.ShouldBe(new DateOnly(startYear, 4, 1));
        row.PeriodEnd.ShouldBe(new DateOnly(startYear + 1, 3, 31));
        var (_, mine) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();
        mine.PeriodStart.ShouldBe(row.PeriodStart!.Value);
    }

    [Fact]
    public async Task BranchResetMonthOverridesOrganizationDefault()
    {
        await SeedPolicyAsync(24, period: WfhAllocationPeriod.Yearly, resetMonth: 4);
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    Period = WfhAllocationPeriod.Yearly, ResetMonth = 11, AllottedDays = 12
                });
            await db.SaveChangesAsync();
        });
        var row = await GetRowAsync();
        row.PeriodStart.ShouldBe(new DateOnly(2025, 11, 1));
        row.PeriodEnd.ShouldBe(new DateOnly(2026, 10, 31));
        row.AllottedDays.ShouldBe(12);
        var (_, mine) = await CreateClient().GETAsync<GetMyWfhBalanceEndpoint, WfhBalanceResponse>();
        mine.PeriodStart.ShouldBe(row.PeriodStart!.Value);
    }

    [Fact]
    public async Task VirtualDetailMatchesDirectoryAndNeverPersistsABalance()
    {
        await SeedPolicyAsync(7);
        var row = await GetRowAsync();
        row.Eligibility.ShouldBe(WfhEligibility.Eligible);
        row.PolicyId.ShouldNotBeNull();
        row.BalanceId.ShouldBeNull();
        row.AllottedDays.ShouldBe(7);
        row.AdjustmentDays.ShouldBe(0);
        row.UsedDays.ShouldBe(0);
        row.PendingDays.ShouldBe(0);
        row.AvailableDays.ShouldBe(7);
        row.PeriodStart.ShouldBe(new DateOnly(2026, 10, 1));
        row.PeriodEnd.ShouldBe(new DateOnly(2026, 10, 31));
        row.CanAdjust.ShouldBeTrue();
        row.AdjustDenialReason.ShouldBeNull();
        row.AdjustmentToken.ShouldNotBeNullOrWhiteSpace();
        var (_, page) = await CreateClient()
                            .GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                                Paging<WfhBalanceDirectoryResponse>>(
                                new() { Filter = $"employeeId={DefaultEmployeeId}" });
        page.Count.ShouldBe(1);
        page.Data.Single().ShouldBeEquivalentTo(row);
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task IneligibleRowsHaveNullBalanceAndPeriodFields(bool disabled)
    {
        if (disabled)
        {
            await SeedPolicyAsync();
            await ExecuteDbContextAsync(async db =>
            {
                var policy = await db.WfhPolicies.SingleAsync();
                policy.IsEnabled = false;
                await db.SaveChangesAsync();
            });
        }
        var row = await GetRowAsync();
        row.Eligibility.ShouldBe(disabled ? WfhEligibility.PolicyDisabled : WfhEligibility.NoPolicy);
        row.PolicyId.ShouldBeNull();
        row.Period.ShouldBeNull();
        row.PeriodStart.ShouldBeNull();
        row.PeriodEnd.ShouldBeNull();
        row.BalanceId.ShouldBeNull();
        row.AllottedDays.ShouldBeNull();
        row.AdjustmentDays.ShouldBeNull();
        row.UsedDays.ShouldBeNull();
        row.PendingDays.ShouldBeNull();
        row.AvailableDays.ShouldBeNull();
        row.CanAdjust.ShouldBeFalse();
        row.AdjustDenialReason.ShouldNotBeNullOrWhiteSpace();
        row.AdjustmentToken.ShouldBeNull();
    }

    [Fact]
    public async Task DisabledBranchPolicyOverridesEnabledOrganizationDefault()
    {
        await SeedPolicyAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, IsEnabled = false,
                    AllottedDays = 10
                });
            await db.SaveChangesAsync();
        });
        (await GetRowAsync()).Eligibility.ShouldBe(WfhEligibility.PolicyDisabled);
    }

    [Fact]
    public async Task EffectiveQuotaAndExactBoundariesExcludeOtherPeriods()
    {
        await SeedPolicyAsync(8);
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhBalances.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Period = WfhAllocationPeriod.Monthly,
                    PeriodStart = new(2026, 9, 1), PeriodEnd = new(2026, 9, 30), AllottedDays = 99
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Period = WfhAllocationPeriod.Yearly,
                    PeriodStart = new(2026, 10, 1), PeriodEnd = new(2027, 9, 30), AllottedDays = 98
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Period = WfhAllocationPeriod.Monthly,
                    PeriodStart = new(2026, 11, 1), PeriodEnd = new(2026, 11, 30), AllottedDays = 97
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Period = WfhAllocationPeriod.Monthly,
                    PeriodStart = new(2026, 10, 1), PeriodEnd = new(2026, 10, 31), AllottedDays = 4,
                    AdjustmentDays = 2, UsedDays = 1, PendingDays = 0.5m
                });
            await db.SaveChangesAsync();
        });
        var row = await GetRowAsync();
        row.AllottedDays.ShouldBe(8);
        row.AvailableDays.ShouldBe(8.5m);
        row.UsedDays.ShouldBe(1);
        row.PendingDays.ShouldBe(0.5m);

        // Reading reflects the policy but does not synchronize persistence.
        (await ExecuteDbContextAsync(db => db.WfhBalances.AsNoTracking().Where(b => b.Id == row.BalanceId)
                                             .Select(b => b.AllottedDays).SingleAsync())).ShouldBe(4);
    }

    [Theory, InlineData("Pacific/Kiritimati", 2027, 1, 1), InlineData("America/Los_Angeles", 2026, 12, 1)]
    public async Task BranchTimezoneDeterminesCurrentPeriod(string timezone, int year, int month, int day)
    {
        await SeedPolicyAsync();
        SetClock(new(2026, 12, 31, 12, 30, 0, TimeSpan.Zero));
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Timezone = timezone;
            await db.SaveChangesAsync();
        });
        var row = await GetRowAsync();
        row.PeriodStart.ShouldBe(new DateOnly(year, month, day));
        row.PeriodEnd.ShouldBe(new DateOnly(year, month, DateTime.DaysInMonth(year, month)));
    }

    [Fact]
    public async Task GridifyFiltersVirtualBalancesAndCountsEmployeesBeforePaging()
    {
        await SeedPolicyAsync();
        await SeedRequestAsync();
        var (response, page) = await CreateClient()
                                   .GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                                       Paging<WfhBalanceDirectoryResponse>>(
                                       new()
                                       {
                                           Filter = "eligibility=Eligible,period=Monthly,availableDays>3", PageSize = 1,
                                           OrderBy = "availableDays desc,employeeName"
                                       });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        page.Data.Single().EmployeeId.ShouldBe(DefaultApproverId);
        page.Data.Single().BalanceId.ShouldBeNull();
        var (_, all) = await CreateClient()
                           .GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery, Paging<WfhBalanceDirectoryResponse>>(
                               new()
                               {
                                   Filter = "periodStart=2026-10-01", PageSize = 1, OrderBy = "availableDays desc"
                               });
        all.Count.ShouldBe(2);
        all.Data.Count().ShouldBe(1);
    }

    [Theory, InlineData(EmployeeStatus.Active), InlineData(EmployeeStatus.Inactive),
     InlineData(EmployeeStatus.Separated)]
    public async Task EmploymentStatusDoesNotHideEmployeeButSoftDeletionDoes(EmployeeStatus status)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.Status = status;
            await db.SaveChangesAsync();
        });
        (await GetRowAsync()).EmployeeId.ShouldBe(DefaultEmployeeId);
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });
        var (response, _) = await CreateClient()
                                .GETAsync<GetWfhBalanceEndpoint, GetWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                                    new() { EmployeeId = DefaultEmployeeId });
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReadAndManagementScopesRemainIndependentAcrossListDetailAndLookups()
    {
        await SeedPolicyAsync();
        var reader = ScopedClient(AppPermissions.AttendanceRead);
        var row = await GetRowAsync(reader);
        row.CanAdjust.ShouldBeFalse();
        row.AdjustDenialReason.ShouldNotBeNullOrWhiteSpace();
        row.AdjustmentToken.ShouldBeNull();
        var manager = ScopedClient(AppPermissions.AttendanceManage);
        var (hidden, _) =
            await manager.GETAsync<GetWfhBalanceEndpoint, GetWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                new() { EmployeeId = DefaultEmployeeId });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (_, page) = await manager.GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                            Paging<WfhBalanceDirectoryResponse>>(new());
        page.Count.ShouldBe(0);
        var (_, options) = await manager.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                               new() { Context = LookupContext.WfhBalanceFilter });
        options.Count.ShouldBe(0);
    }

    [Fact]
    public async Task FilterLookupsIncludeUnmaterializedEmployeesAndHonorSelectedBranch()
    {
        var department = new Department
        {
            OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "WFH directory department"
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(department);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            assignment.DepartmentId = department.Id;
            await db.SaveChangesAsync();
        });
        var client = CreateClient();
        var (_, employees) = await client.GETAsync<GetEmployeesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                                 new() { Context = LookupContext.WfhBalanceFilter, BranchId = DefaultBranchId });
        employees.Data.Select(e => e.Id).ShouldContain(DefaultEmployeeId);
        var (_, branches) = await client.GETAsync<GetBranchesOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                                new() { Context = LookupContext.WfhBalanceFilter });
        branches.Data.Select(e => e.Id).ShouldContain(DefaultBranchId);
        var (_, departments) =
            await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = LookupContext.WfhBalanceFilter, BranchId = DefaultBranchId });
        departments.Data.Select(e => e.Id).ShouldBe([department.Id]);
        var (_, wrongBranch) =
            await client.GETAsync<GetDepartmentsOptionsEndpoint, LookupRequest, Paging<LookupOption>>(
                new() { Context = LookupContext.WfhBalanceFilter, BranchId = Guid.NewGuid() });
        wrongBranch.Count.ShouldBe(0);
    }

    [Fact]
    public void SchemaPublishesDirectoryEnumsAndExcludesActionsAndSnapshotMetadata()
    {
        var schema = JsonSerializer.SerializeToElement(SchemaRegistry.AllSchemas["WfhBalances"]);
        var fields = schema.GetProperty("Fields");
        fields.TryGetProperty("eligibility", out var eligibility).ShouldBeTrue();
        eligibility.GetRawText().ShouldContain("No policy");
        fields.GetProperty("period").GetRawText().ShouldContain("Yearly");
        foreach (var name in new[]
                 {
                     "canAdjust", "adjustDenialReason", "adjustmentToken", "organizationId",
                     "policyVersion", "balanceVersion", "deletedAt", "concurrencyToken"
                 })
            fields.TryGetProperty(name, out _).ShouldBeFalse();
    }

    private HttpClient ScopedClient(string permission)
        => CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", permission));

    private async Task<WfhBalanceDirectoryResponse> GetRowAsync(HttpClient? client = null)
    {
        var (response, row) = await (client ?? CreateClient())
                                  .GETAsync<GetWfhBalanceEndpoint, GetWfhBalanceRequest, WfhBalanceDirectoryResponse>(
                                      new() { EmployeeId = DefaultEmployeeId });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return row;
    }

    private void SetClock(DateTimeOffset instant)
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(instant);
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
    }
}