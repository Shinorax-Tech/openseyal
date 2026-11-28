using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Domain.Entities;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.BackgroundJobs;

public class HourlyRouteSyncJobTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task HourlyRouteSyncJob_FlushesAndOrdersBufferedPings()
    {
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2026, 8, 17),
            CheckIn = new(2026, 8, 17, 9, 0, 0, DateTimeKind.Utc)
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var later = new RoutePingRecord { Lat = 12.973, Lng = 77.596, RecordedAt = session.CheckIn.AddMinutes(10) };
        var earlier = new RoutePingRecord { Lat = 12.972, Lng = 77.595, RecordedAt = session.CheckIn.AddMinutes(5) };
        RedisDbMock.Setup(db => db.SortedSetRangeByRankAsync(
                       "seyal:route_sessions",
                       0,
                       -1,
                       Order.Ascending,
                       CommandFlags.None))
                   .ReturnsAsync([session.Id.ToString()]);
        RedisDbMock.Setup(db => db.KeyExistsAsync($"seyal:route:{session.Id}", CommandFlags.None)).ReturnsAsync(true);
        RedisDbMock.Setup(db => db.KeyRenameAsync(
            $"seyal:route:{session.Id}",
            $"seyal:route:{session.Id}:processing",
            When.Always,
            CommandFlags.None)).ReturnsAsync(true);
        RedisDbMock.Setup(db => db.ListRangeAsync($"seyal:route:{session.Id}:processing", 0, -1, CommandFlags.None))
                   .ReturnsAsync([JsonSerializer.Serialize(later), JsonSerializer.Serialize(earlier)]);
        RedisDbMock.Setup(db => db.KeyDeleteAsync($"seyal:route:{session.Id}:processing", CommandFlags.None))
                   .ReturnsAsync(true);

        var context = new Mock<IJobExecutionContext>();
        context.SetupGet(c => c.CancellationToken).Returns(CancellationToken.None);
        var job = new HourlyRouteSyncJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<HourlyRouteSyncJob>.Instance);

        await job.Execute(context.Object);

        var persisted =
            await ExecuteDbContextAsync(db
                => db.AttendanceSessions.AsNoTracking().SingleAsync(s => s.Id == session.Id));
        persisted.RoutePings.Select(p => p.RecordedAt).ShouldBe([earlier.RecordedAt, later.RecordedAt]);
        RedisDbMock.Verify(
            db => db.KeyDeleteAsync($"seyal:route:{session.Id}:processing", CommandFlags.None),
            Times.Once);
    }
}