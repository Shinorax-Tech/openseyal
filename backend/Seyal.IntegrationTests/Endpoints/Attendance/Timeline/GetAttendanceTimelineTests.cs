using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timeline;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Timeline;

public class GetAttendanceTimelineTests : SeyalTestBase
{
    private static readonly DateOnly Date = new(2026, 1, 22);
    private static readonly DateTime Now = new(2026, 1, 22, 14, 15, 0, DateTimeKind.Utc);

    public GetAttendanceTimelineTests(SeyalAppFixture app) : base(app)
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(Now));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
    }

    private async Task<Guid> SeedAsync(bool punches = false)
    {
        return await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Timezone = "UTC";
            var shift = new Shift
            {
                OrganizationId = DefaultOrganizationId, Name = "Split", StartTime = new(9, 0), EndTime = new(18, 0),
                WorkingPeriods =
                [
                    new() { StartTime = new(9, 0), EndTime = new(12, 0) },
                    new() { StartTime = new(13, 0), EndTime = new(18, 0) }
                ]
            };
            db.Shifts.Add(shift);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            assignment.ShiftId = shift.Id;

            if (punches)
            {
                db.AttendanceSessions.AddRange(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = Date,
                        CheckIn = Now.Date.AddHours(9), CheckOut = Now.Date.AddHours(12), Timezone = "UTC"
                    },
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = Date,
                        CheckIn = Now.Date.AddHours(13), Timezone = "UTC"
                    });
            }
            await db.SaveChangesAsync();

            return shift.Id;
        });
    }

    [Fact]
    public async Task Timeline_NoTimesheetOrPunches_StillReturnsEveryEligibleDay()
    {
        await SeedAsync();
        var (http, result) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                                 AttendanceTimelineResponse>(new() { From = Date, To = Date.AddDays(2) });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Count.ShouldBe(1);
        var employee = result.Data.Single();
        employee.Days.Select(d => d.Date).ShouldBe(new[] { Date, Date.AddDays(1), Date.AddDays(2) });
        employee.Days[0].TimesheetId.ShouldBeNull();
        employee.Days[0].Summary.CompletedMinutes.ShouldBe(0);
        employee.Days[0].Schedule.ExpectedMinutes.ShouldBe(480);
        employee.Days[2].Schedule.Kind.ShouldBe(AttendanceScheduleKind.RestDay);
        employee.Days[0].Sessions.ShouldBeNull();
        var json = await http.Content.ReadAsStringAsync();
        json.ShouldNotContain("\"sessions\"");
        json.ShouldContain("\"timesheetId\":null");
    }

    [Fact]
    public async Task Timeline_Abigail_Returns180Completed75Active480Expected()
    {
        await SeedAsync(true);
        var (http, result) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                                 AttendanceTimelineResponse>(
                                 new() { From = Date, To = Date, Detail = AttendanceTimelineDetail.Sessions });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.GeneratedAt.ShouldBe(Now);
        var day = result.Data.Single().Days.Single();
        day.Schedule.ExpectedMinutes.ShouldBe(480);
        day.Summary.CompletedMinutes.ShouldBe(180);
        day.Summary.ActiveMinutes.ShouldBe(75);
        day.Summary.HasErrors.ShouldBeFalse();
        day.Sessions!.Select(s => s.State)
           .ShouldBe(new[] { AttendanceSessionState.Completed, AttendanceSessionState.Active });
        day.Schedule.WorkingPeriods.Single(p => p.StartAt.Hour == 13).EndAt.Hour.ShouldBe(18);
    }

    [Theory, InlineData(AttendanceTimelineDetail.Summary, 367, 25, null),
     InlineData(AttendanceTimelineDetail.Sessions, 32, 25, null),
     InlineData(AttendanceTimelineDetail.Summary, 1, 101, null),
     InlineData(AttendanceTimelineDetail.Summary, 1, 25, "invalid/zone"),
     InlineData(AttendanceTimelineDetail.Summary, 1, 25, "India Standard Time")]
    public async Task Timeline_ExcessiveOrInvalidInputs_Return400(AttendanceTimelineDetail detail,
                                                                  int days,
                                                                  int size,
                                                                  string? zone)
    {
        var (http, _) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                            AttendanceTimelineResponse>(
                            new()
                            {
                                From = Date, To = Date.AddDays(days - 1), Detail = detail, PageSize = size,
                                DisplayTimezone = zone
                            });
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Timeline_InvalidFilterOrOrder_Returns400()
    {
        foreach (var req in new[]
                 {
                     new GetAttendanceTimelineRequest { From = Date, To = Date, Filter = "unknown=foo" },
                     new GetAttendanceTimelineRequest { From = Date, To = Date, OrderBy = "days" }
                 })
        {
            var (http, _) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                                AttendanceTimelineResponse>(req);
            http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task Timeline_ShiftEditedTomorrow_PreservesHistoricalPeriods()
    {
        var shiftId = await SeedAsync();
        var tomorrowClock = new Mock<TimeProvider>();
        tomorrowClock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(Now.AddDays(1)));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = tomorrowClock.Object;
        await ExecuteDbContextAsync(async db =>
        {
            var shift = await db.Shifts.SingleAsync(s => s.Id == shiftId);
            shift.WorkingPeriods = [new() { StartTime = new(9, 0), EndTime = new(16, 0) }];
            await db.SaveChangesAsync();
        });
        var (http, result) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                                 AttendanceTimelineResponse>(new() { From = Date, To = Date.AddDays(1) });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Data.Single().Days.Select(d => d.Schedule.ExpectedMinutes).ShouldBe(new int?[] { 480, 420 });
    }

    [Fact]
    public async Task Timeline_TransferredEmployee_FiltersDatedAssignmentsAndScopesEachDay()
    {
        await SeedAsync();
        var other = Guid.NewGuid();
        var worker = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new()
                {
                    Id = other, OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER", Timezone = "UTC"
                });
            var userId = Guid.NewGuid();
            db.Employees.Add(
                new()
                {
                    Id = worker,
                    OrganizationId = DefaultOrganizationId,
                    JoinedAt = Date.AddYears(-1),
                    UserId = userId,
                    User = new()
                    {
                        Id = userId, OrganizationId = DefaultOrganizationId, FirstName = "Abigail",
                        LastName = "Worker", Email = $"{userId}@test.com", ClerkId = $"clerk_{userId:N}"
                    },
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = Date.AddYears(-1),
                            BranchId = DefaultBranchId
                        }
                    ]
                });
            await db.SaveChangesAsync();
            var old = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == worker);
            old.EffectiveTo = Date.AddDays(1);
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = worker, BranchId = other,
                    EffectiveFrom = Date.AddDays(1)
                });
            await db.SaveChangesAsync();
        });
        var request = new GetAttendanceTimelineRequest
            { From = Date, To = Date.AddDays(1), Filter = $"branchId={other}" };
        var (_, global) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                              AttendanceTimelineResponse>(request);
        global.Count.ShouldBe(1);
        global.Data.Single().EmployeeId.ShouldBe(worker);
        global.Data.Single().Days.Select(d => d.BranchId).ShouldBe(new[] { DefaultBranchId, other });
        var scoped = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [DefaultBranchId])
                    }));
        });
        var (_, denied) = await scoped.GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                              AttendanceTimelineResponse>(request);
        denied.Count.ShouldBe(0);
        denied.Data.ShouldBeEmpty();
        request.Filter = $"employeeId={worker}";
        var (_, allowed) = await scoped.GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                               AttendanceTimelineResponse>(request);
        allowed.Count.ShouldBe(1);
        allowed.Data.Single().Days.Select(d => d.Date).ShouldBe(new[] { Date });
    }

    [Fact]
    public async Task Timeline_OvernightCarryIn_IsDrawnButDoesNotChangeTodaysSummary()
    {
        await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = Date.AddDays(-1), CheckIn = Now.Date.AddHours(-2), CheckOut = Now.Date.AddHours(6),
                    Timezone = "UTC"
                });
            await db.SaveChangesAsync();
        });
        var (http, result) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                                 AttendanceTimelineResponse>(
                                 new() { From = Date, To = Date, Detail = AttendanceTimelineDetail.Sessions });
        http.StatusCode.ShouldBe(HttpStatusCode.OK);
        var day = result.Data.Single().Days.Single();
        day.Summary.CompletedMinutes.ShouldBe(0);
        day.Sessions!.Single().WorkDate.ShouldBe(Date.AddDays(-1));
        day.Sessions!.Single().CompletedMinutes.ShouldBe(480);
    }

    [Fact]
    public async Task Timeline_NoPermission_ReturnsOnlySelfAndDirectReport_WithStablePaging()
    {
        await SeedAsync();
        var reportId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            foreach (var id in new[] { reportId, Guid.NewGuid() })
            {
                var userId = Guid.NewGuid();
                db.Employees.Add(
                    new()
                    {
                        Id = id,
                        OrganizationId = DefaultOrganizationId,
                        JoinedAt = Date.AddYears(-1),
                        UserId = userId,
                        User = new()
                        {
                            Id = userId, OrganizationId = DefaultOrganizationId, FirstName = "Aaron",
                            LastName = "Worker",
                            ClerkId = $"clerk_{userId:N}", Email = $"{userId}@test.com"
                        },
                        Assignments =
                        [
                            new()
                            {
                                OrganizationId = DefaultOrganizationId, EffectiveFrom = Date.AddYears(-1),
                                BranchId = DefaultBranchId
                            }
                        ]
                    });
            }
            await db.SaveChangesAsync();
            db.EmployeeSupervisors.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = reportId,
                    SupervisorId = DefaultEmployeeId
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var req = new GetAttendanceTimelineRequest { From = Date, To = Date, PageSize = 1 };
        var (_, first) = await client.GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                             AttendanceTimelineResponse>(req);
        first.Count.ShouldBe(2);
        first.Data.Single().EmployeeId.ShouldBe(reportId);
        req.Page = 2;
        var (_, second) = await client.GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                              AttendanceTimelineResponse>(req);
        second.Count.ShouldBe(2);
        second.Data.Single().EmployeeId.ShouldBe(DefaultEmployeeId);
    }

    [Fact]
    public async Task Timeline_OvernightOpenSession_UsesShiftEndPlusGrace()
    {
        var shiftId = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var shift = await db.Shifts.SingleAsync(s => s.Id == shiftId);
            shift.WorkingPeriods = [new() { StartTime = new(22, 0), EndTime = new(6, 0), EndDayOffset = 1 }];
            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = Date, CheckIn = Now.Date.AddHours(22), Timezone = "UTC"
                });
            await db.SaveChangesAsync();
        });
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(Now.Date.AddDays(1).AddHours(2)));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        var req = new GetAttendanceTimelineRequest
            { From = Date, To = Date, Detail = AttendanceTimelineDetail.Sessions };
        var (_, active) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                              AttendanceTimelineResponse>(req);
        active.Data.Single().Days.Single().Sessions!.Single().State.ShouldBe(AttendanceSessionState.Active);
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(Now.Date.AddDays(1).AddHours(8).AddMinutes(1)));
        var (_, overdue) = await CreateClient().GETAsync<GetAttendanceTimelineEndpoint, GetAttendanceTimelineRequest,
                               AttendanceTimelineResponse>(req);
        overdue.Data.Single().Days.Single().Sessions!.Single().Issues.Single().Code
               .ShouldBe(AttendanceSessionIssueCode.MissingCheckout);
    }
}