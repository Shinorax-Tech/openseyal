using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class ClockOutTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static DateOnly GetToday()
        => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task ClockOut_WithActiveSession_ClosesSessionAndRollsUpTimesheet()
    {
        var today = GetToday();
        var checkInTime = DateTime.UtcNow.AddHours(-4);

        var openSession = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            CheckIn = checkInTime
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            Status = AttendanceStatus.Present,
            HoursWorked = 0m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(openSession);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient(openSession);

        var (rsp, res) = await client.POSTAsync<ClockOutEndpoint, ClockOutRequest, ClockOutResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.SessionMinutes.ShouldBeGreaterThan(230);
        res.TotalHoursWorkedToday.ShouldBeGreaterThan(3.9m);

        var closedSession = await FindEntityAsync<AttendanceSession>(openSession.Id);
        closedSession.ShouldNotBeNull();
        closedSession.CheckOut.ShouldNotBeNull();

        var updatedTimesheet = await ExecuteDbContextAsync(async db =>
                                   await db.TimeSheets.AsNoTracking().FirstAsync(t
                                       => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        updatedTimesheet.HoursWorked.ShouldBeGreaterThan(3.9m);
        updatedTimesheet.Status.ShouldBe(AttendanceStatus.Present);
    }

    [Fact]
    public async Task ClockOut_MultipleSessions_AccumulatesHoursWorked()
    {
        var today = GetToday();

        var s1 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            CheckIn = DateTime.UtcNow.AddHours(-6),
            CheckOut = DateTime.UtcNow.AddHours(-4),
            TotalMinutes = 120
        };
        var s2 = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            CheckIn = DateTime.UtcNow.AddHours(-3),
            CheckOut = null // Open session
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            HoursWorked = 2m
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.AttendanceSessions.AddRangeAsync(s1, s2);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient(s2);

        var (rsp, res) = await client.POSTAsync<ClockOutEndpoint, ClockOutRequest, ClockOutResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // 2 hours (s1) + ~3 hours (s2) = ~5 hours
        res.TotalHoursWorkedToday.ShouldBeGreaterThan(4.9m);

        var updatedTimesheet = await ExecuteDbContextAsync(async db =>
                                   await db.TimeSheets.AsNoTracking().FirstAsync(t
                                       => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        updatedTimesheet.HoursWorked.ShouldBeGreaterThan(4.9m);
        updatedTimesheet.Status.ShouldBe(AttendanceStatus.Present);
    }

    [Fact]
    public async Task ClockOut_OnRestDay_CalculatesHoursAndTimesheetPresent()
    {
        var today = GetToday();
        var todayDayOfWeek = DateTime.UtcNow.DayOfWeek;

        // Force today to be a rest day
        var restDayProfile = new WorkWeekProfile
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"RestDayOutProfile_{Guid.NewGuid():N}",
            Monday = todayDayOfWeek == DayOfWeek.Monday ? [] : [1, 2, 3, 4, 5],
            Tuesday = todayDayOfWeek == DayOfWeek.Tuesday ? [] : [1, 2, 3, 4, 5],
            Wednesday = todayDayOfWeek == DayOfWeek.Wednesday ? [] : [1, 2, 3, 4, 5],
            Thursday = todayDayOfWeek == DayOfWeek.Thursday ? [] : [1, 2, 3, 4, 5],
            Friday = todayDayOfWeek == DayOfWeek.Friday ? [] : [1, 2, 3, 4, 5],
            Saturday = todayDayOfWeek == DayOfWeek.Saturday ? [] : [1, 2, 3, 4, 5],
            Sunday = todayDayOfWeek == DayOfWeek.Sunday ? [] : [1, 2, 3, 4, 5]
        };

        var openSession = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            CheckIn = DateTime.UtcNow.AddHours(-4),
            CheckOut = null
        };
        var timesheet = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            HoursWorked = 0m,
            Status = AttendanceStatus.RestDay // Initially a rest day
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(restDayProfile);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().WorkWeekProfileId = restDayProfile.Id;

            db.AttendanceSessions.Add(openSession);
            db.TimeSheets.Add(timesheet);
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient(openSession);

        var (rsp, _) = await client.POSTAsync<ClockOutEndpoint, ClockOutRequest, ClockOutResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var verifiedTimesheet = await ExecuteDbContextAsync(async db =>
                                    await db.TimeSheets.AsNoTracking().FirstAsync(t
                                        => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        verifiedTimesheet.HoursWorked.ShouldBeGreaterThan(3.9m);
        verifiedTimesheet.Status.ShouldBe(AttendanceStatus.Present);

        // Cleanup
        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            cleanEmp.Assignments.Single().WorkWeekProfileId = null;
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task ClockOut_ContinuousTracking_PersistsLocationAndFlushesBufferedRoute()
    {
        var checkIn = DateTime.UtcNow.AddHours(-1);
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            Date = DateOnly.FromDateTime(checkIn), CheckIn = checkIn
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, FullDayHours = 8m, HalfDayHours = 4m,
                    TrackingMode = LocationTrackingMode.Continuous,
                    LocationPingIntervalMinutes = (int)LocationPingInterval.FiveMinutes
                });
            db.AttendanceSessions.Add(session);
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = session.Date, Status = AttendanceStatus.Present
                });
            await db.SaveChangesAsync();
        });

        var ping = new RoutePingRecord { Lat = 12.972, Lng = 77.595, RecordedAt = checkIn.AddMinutes(30) };
        RedisDbMock.Setup(db => db.KeyExistsAsync($"seyal:route:{session.Id}", CommandFlags.None)).ReturnsAsync(true);
        RedisDbMock.Setup(db => db.KeyRenameAsync(
            $"seyal:route:{session.Id}",
            $"seyal:route:{session.Id}:processing",
            When.Always,
            CommandFlags.None)).ReturnsAsync(true);
        RedisDbMock.Setup(db => db.ListRangeAsync($"seyal:route:{session.Id}:processing", 0, -1, CommandFlags.None))
                   .ReturnsAsync([JsonSerializer.Serialize(ping)]);
        RedisDbMock.Setup(db => db.KeyDeleteAsync($"seyal:route:{session.Id}:processing", CommandFlags.None))
                   .ReturnsAsync(true);
        RedisDbMock.Setup(db => db.SortedSetRemoveAsync(
            "seyal:route_sessions",
            session.Id.ToString(),
            CommandFlags.None)).ReturnsAsync(true);

        var client = CreateIdempotentClient(session);
        var (response, _) = await client.POSTAsync<ClockOutEndpoint, ClockOutRequest, ClockOutResponse>(
                                new() { Lat = 12.980, Lng = 77.600 });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var closed =
            await ExecuteDbContextAsync(db
                => db.AttendanceSessions.AsNoTracking().SingleAsync(s => s.Id == session.Id));
        closed.CheckOutLocation!.X.ShouldBe(77.600);
        closed.CheckOutLocation.Y.ShouldBe(12.980);
        closed.RoutePings.ShouldHaveSingleItem();
        closed.RoutePings[0].RecordedAt.ShouldBe(ping.RecordedAt);
        RedisDbMock.Verify(
            db => db.SortedSetRemoveAsync("seyal:route_sessions", session.Id.ToString(), CommandFlags.None),
            Times.Once);
    }
}