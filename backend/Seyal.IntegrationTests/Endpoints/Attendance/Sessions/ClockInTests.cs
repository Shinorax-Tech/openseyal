using System.Net;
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

public class ClockInTests : SeyalTestBase
{
    public ClockInTests(SeyalAppFixture app) : base(app)
    {
        var mockTime = new Mock<TimeProvider>();

        // July 13, 2026 is a Monday (working day by default)
        mockTime.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2026, 7, 13, 9, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = mockTime.Object;
    }

    private DateTime GetUtcNow()
    {
        if (SeyalAppFixture.TimeProviderDictionary.TryGetValue(TestExecutionId, out var provider))
            return provider.GetUtcNow().UtcDateTime;

        return TimeProvider.System.GetUtcNow().UtcDateTime;
    }

    private DateOnly GetToday()
        => DateOnly.FromDateTime(GetUtcNow());

    [Fact]
    public async Task ClockIn_OnTime_CreatesSessionAndTimesheetPresent()
    {
        var today = GetToday();
        var localNow = TimeOnly.FromDateTime(GetUtcNow());

        // Create a shift that started 5 minutes ago with a 15-minute grace period
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"OnTimeShift_{Guid.NewGuid():N}",
            StartTime = localNow.AddMinutes(-5),
            EndTime = localNow.AddHours(8),
            GracePeriodMinutes = 15
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().ShiftId = shift.Id;
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, ClockInResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Status.ShouldBe(AttendanceStatus.Present);

        var verifiedTimesheet = await ExecuteDbContextAsync(async db =>
                                    await db.TimeSheets.AsNoTracking().FirstAsync(t
                                        => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        verifiedTimesheet.Status.ShouldBe(AttendanceStatus.Present);

        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            cleanEmp.Assignments.Single().ShiftId = null;
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task ClockIn_OpenSessionFromYesterday_BlocksDuplicateClockIn()
    {
        var yesterday = GetToday().AddDays(-1);

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = yesterday,
                    CheckIn = GetUtcNow().AddHours(-10),
                    CheckOut = null // Open session from yesterday
                });
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, EmptyResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("You are already clocked in");
    }

    [Fact]
    public async Task ClockIn_Late_CreatesSessionAndTimesheetLate()
    {
        var today = GetToday();
        var localNow = TimeOnly.FromDateTime(GetUtcNow());

        // Create a shift that started 1 hour ago with a 10-minute grace period
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"LateShift_{Guid.NewGuid():N}",
            StartTime = localNow.AddHours(-1),
            EndTime = localNow.AddHours(7),
            GracePeriodMinutes = 10
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().ShiftId = shift.Id;
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, ClockInResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Status.ShouldBe(AttendanceStatus.Late);

        var verifiedTimesheet = await ExecuteDbContextAsync(async db =>
                                    await db.TimeSheets.AsNoTracking().FirstAsync(t
                                        => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        verifiedTimesheet.Status.ShouldBe(AttendanceStatus.Late);

        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            cleanEmp.Assignments.Single().ShiftId = null;
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task ClockIn_AlreadyClockedIn_ReturnsBadRequest()
    {
        var today = GetToday();

        await ExecuteDbContextAsync(async db =>
        {
            var existing = await db.AttendanceSessions.FirstOrDefaultAsync(s =>
                               s.EmployeeId == DefaultEmployeeId && s.Date == today && s.CheckOut == null);

            if (existing == null)
            {
                db.AttendanceSessions.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        EmployeeId = DefaultEmployeeId,
                        Date = today,
                        CheckIn = GetUtcNow()
                    });
                await db.SaveChangesAsync();
            }
        });

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, EmptyResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ClockIn_OnRestDay_CreatesSessionAndTimesheetPresent()
    {
        var today = GetToday();
        var todayDayOfWeek = GetUtcNow().DayOfWeek;

        // Create a profile where today is explicitly a rest day
        var restDayProfile = new WorkWeekProfile
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"RestDayProfile_{Guid.NewGuid():N}",
            Monday = todayDayOfWeek == DayOfWeek.Monday ? [] : [1, 2, 3, 4, 5],
            Tuesday = todayDayOfWeek == DayOfWeek.Tuesday ? [] : [1, 2, 3, 4, 5],
            Wednesday = todayDayOfWeek == DayOfWeek.Wednesday ? [] : [1, 2, 3, 4, 5],
            Thursday = todayDayOfWeek == DayOfWeek.Thursday ? [] : [1, 2, 3, 4, 5],
            Friday = todayDayOfWeek == DayOfWeek.Friday ? [] : [1, 2, 3, 4, 5],
            Saturday = todayDayOfWeek == DayOfWeek.Saturday ? [] : [1, 2, 3, 4, 5],
            Sunday = todayDayOfWeek == DayOfWeek.Sunday ? [] : [1, 2, 3, 4, 5]
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(restDayProfile);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().WorkWeekProfileId = restDayProfile.Id;
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, ClockInResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Status.ShouldBe(AttendanceStatus.Present);

        var verifiedTimesheet = await ExecuteDbContextAsync(async db =>
                                    await db.TimeSheets.AsNoTracking().FirstAsync(t
                                        => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        verifiedTimesheet.Status.ShouldBe(AttendanceStatus.Present);

        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            cleanEmp.Assignments.Single().WorkWeekProfileId = null;
            await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task ClockIn_OnMandatoryHoliday_CreatesSessionAndTimesheetPresent()
    {
        var today = GetToday();

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Name = "Dynamic Holiday Override",
                    Date = today,
                    Type = PublicHolidayType.Mandatory
                });
            await db.SaveChangesAsync();
        });

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, ClockInResponse>(new());

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Status.ShouldBe(AttendanceStatus.Present);

        var verifiedTimesheet = await ExecuteDbContextAsync(async db =>
                                    await db.TimeSheets.AsNoTracking().FirstAsync(t
                                        => t.EmployeeId == DefaultEmployeeId && t.Date == today));
        verifiedTimesheet.Status.ShouldBe(AttendanceStatus.Present);
    }

    [Fact]
    public async Task ClockIn_ContinuousTracking_RequiresAndPersistsLocation()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    FullDayHours = 8m,
                    HalfDayHours = 4m,
                    TrackingMode = LocationTrackingMode.Continuous,
                    LocationPingIntervalMinutes = (int)LocationPingInterval.FiveMinutes
                });
            await db.SaveChangesAsync();
        });

        var missingLocationClient = CreateIdempotentClient();
        var (missingLocationResponse, _) =
            await missingLocationClient.POSTAsync<ClockInEndpoint, ClockInRequest, EmptyResponse>(new());
        missingLocationResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var client = CreateIdempotentClient();
        var request = new ClockInRequest { Lat = 12.9716, Lng = 77.5946, AccuracyMeters = 8 };
        var (response, _) = await client.POSTAsync<ClockInEndpoint, ClockInRequest, ClockInResponse>(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var session = await ExecuteDbContextAsync(db => db.AttendanceSessions.AsNoTracking()
                                                          .SingleAsync(s => s.EmployeeId == DefaultEmployeeId));
        session.CheckInLocation.ShouldNotBeNull();
        session.CheckInLocation.X.ShouldBe(77.5946);
        session.CheckInLocation.Y.ShouldBe(12.9716);
        RedisDbMock.Verify(
            db => db.SortedSetAddAsync(
                "seyal:route_sessions",
                session.Id.ToString(),
                It.IsAny<double>(),
                SortedSetWhen.Always,
                CommandFlags.None),
            Times.Once);
    }
}