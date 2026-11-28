using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class GetTodayAttendanceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTodayAttendance_UnauthorizedCaller_ReturnsForbidden()
    {
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none"); });

        var (rsp, _) = await client.GETAsync<GetTodayAttendanceEndpoint, EmptyResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetTodayAttendance_EmptyStartOfDay_ReturnsInitialState()
    {
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetTodayAttendanceEndpoint, TodayAttendanceResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.IsClockedIn.ShouldBeFalse();
        res.ActiveSessionStart.ShouldBeNull();
        res.ActiveSessionElapsedSeconds.ShouldBeNull();
        res.Sessions.ShouldBeEmpty();
        res.TotalHoursWorked.ShouldBe(0m);
    }

    [Fact]
    public async Task GetTodayAttendance_CurrentlyClockedIn_ReturnsActiveSessionAndElapsedSeconds()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var checkInTime = DateTime.UtcNow.AddMinutes(-45);

        await ExecuteDbContextAsync(async db =>
        {
            var activeSession = new AttendanceSession
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = today,
                CheckIn = checkInTime,
                CheckOut = null
            };
            db.AttendanceSessions.Add(activeSession);
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = today,
                    HoursWorked = 4m,
                    Status = AttendanceStatus.Present
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetTodayAttendanceEndpoint, TodayAttendanceResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.IsClockedIn.ShouldBeTrue();
        res.ActiveSessionStart.ShouldNotBeNull();
        res.ActiveSessionStart.Value.ShouldBe(checkInTime, TimeSpan.FromSeconds(1));
        res.ActiveSessionElapsedSeconds.ShouldNotBeNull();
        res.ActiveSessionElapsedSeconds.Value.ShouldBeGreaterThan(2600); // ~2700 seconds (45 min)
        res.TotalHoursWorked.ShouldBeInRange(4.75m, 4.76m);
        res.Sessions.ShouldContain(s => s.Id != Guid.Empty && !string.IsNullOrWhiteSpace(s.ConcurrencyToken));
        res.Sessions.Count.ShouldBe(1);
        res.Sessions.First().CheckOut.ShouldBeNull();
    }

    [Fact]
    public async Task GetTodayAttendance_OvernightOpenSession_IncludesActiveSessionInSessions()
    {
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var checkInTime = DateTime.UtcNow.AddHours(-2); // Checked in 2 hours ago yesterday
        var activeSession = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = yesterday,
            CheckIn = checkInTime,
            CheckOut = null
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(activeSession);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetTodayAttendanceEndpoint, TodayAttendanceResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.IsClockedIn.ShouldBeTrue();
        res.ActiveSessionStart.ShouldNotBeNull();
        res.ActiveSessionElapsedSeconds.ShouldNotBeNull();
        res.ActiveSessionElapsedSeconds.Value.ShouldBeGreaterThan(7100); // ~7200 seconds (2 hours)
        res.TotalHoursWorked.ShouldBeInRange(2m, 2.01m);
        res.Sessions.Count.ShouldBe(1);
        res.Sessions.Single().Id.ShouldBe(activeSession.Id);
        res.Sessions.Single().CheckOut.ShouldBeNull();
    }

    [Fact]
    public async Task GetTodayAttendance_MultipleClosedSessions_ReturnsSummarizedRollup()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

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
            CheckOut = DateTime.UtcNow.AddHours(-1),
            TotalMinutes = 120
        };
        var ts = new TimeSheet
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = today,
            HoursWorked = 4.00m,
            Status = AttendanceStatus.Present
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.AttendanceSessions.AddRangeAsync(s1, s2);
            db.TimeSheets.Add(ts);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetTodayAttendanceEndpoint, TodayAttendanceResponse>();

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.IsClockedIn.ShouldBeFalse();
        res.TotalHoursWorked.ShouldBe(4.00m);
        res.Sessions.Count.ShouldBe(2);
        res.Sessions.All(s => s.CheckOut.HasValue).ShouldBeTrue();
    }
}