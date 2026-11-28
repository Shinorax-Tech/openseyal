using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.BackgroundJobs;

public class StaleSessionMonitorJobTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task StaleSessionMonitorJob_AutoClocksOutWhenLastPingExceedsTwoIntervals()
    {
        var now = new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Utc);
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = DateOnly.FromDateTime(now),
            CheckIn = now.AddMinutes(-30)
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, FullDayHours = 8m, HalfDayHours = 4m,
                    TrackingMode = LocationTrackingMode.Continuous,
                    LocationPingIntervalMinutes = (int)LocationPingInterval.FiveMinutes,
                    AutoCheckoutOnMissingPings = true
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

        var lastPing = now.AddMinutes(-11);
        RedisDbMock
            .Setup(db => db.SortedSetScoreAsync("seyal:route_sessions", session.Id.ToString(), CommandFlags.None))
            .ReturnsAsync(lastPing.Ticks);
        RedisDbMock.Setup(db => db.KeyExistsAsync($"seyal:route:{session.Id}", CommandFlags.None)).ReturnsAsync(false);
        RedisDbMock.Setup(db => db.SortedSetRemoveAsync(
            "seyal:route_sessions",
            session.Id.ToString(),
            CommandFlags.None)).ReturnsAsync(true);

        var clock = new Mock<TimeProvider>();
        clock.Setup(p => p.GetUtcNow()).Returns(new DateTimeOffset(now));
        var context = new Mock<IJobExecutionContext>();
        context.SetupGet(c => c.CancellationToken).Returns(CancellationToken.None);
        var job = new StaleSessionMonitorJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<StaleSessionMonitorJob>.Instance,
            clock.Object);

        await job.Execute(context.Object);

        var closed =
            await ExecuteDbContextAsync(db
                => db.AttendanceSessions.AsNoTracking().SingleAsync(s => s.Id == session.Id));
        closed.CheckOut.ShouldBe(lastPing);
        closed.TotalMinutes.ShouldBe(19);
        var timesheet = await ExecuteDbContextAsync(db
                            => db.TimeSheets.AsNoTracking().SingleAsync(t => t.EmployeeId == DefaultEmployeeId));
        timesheet.HoursWorked.ShouldBe(0.32m);
        RedisDbMock.Verify(
            db => db.SortedSetRemoveAsync("seyal:route_sessions", session.Id.ToString(), CommandFlags.None),
            Times.Once);
    }

    [Fact]
    public async Task StaleSessionMonitorJob_RecentPingLeavesSessionOpen()
    {
        var now = new DateTime(2026, 8, 17, 12, 0, 0, DateTimeKind.Utc);
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = DateOnly.FromDateTime(now),
            CheckIn = now.AddMinutes(-30)
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, FullDayHours = 8m, HalfDayHours = 4m,
                    TrackingMode = LocationTrackingMode.Continuous,
                    LocationPingIntervalMinutes = (int)LocationPingInterval.FiveMinutes,
                    AutoCheckoutOnMissingPings = true
                });
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        RedisDbMock
            .Setup(db => db.SortedSetScoreAsync("seyal:route_sessions", session.Id.ToString(), CommandFlags.None))
            .ReturnsAsync(now.AddMinutes(-9).Ticks);
        var clock = new Mock<TimeProvider>();
        clock.Setup(p => p.GetUtcNow()).Returns(new DateTimeOffset(now));
        var context = new Mock<IJobExecutionContext>();
        context.SetupGet(c => c.CancellationToken).Returns(CancellationToken.None);

        await new StaleSessionMonitorJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<StaleSessionMonitorJob>.Instance,
            clock.Object).Execute(context.Object);

        var current =
            await ExecuteDbContextAsync(db
                => db.AttendanceSessions.AsNoTracking().SingleAsync(s => s.Id == session.Id));
        current.CheckOut.ShouldBeNull();
        RedisDbMock.Verify(
            db => db.SortedSetRemoveAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), CommandFlags.None),
            Times.Never);
    }
}