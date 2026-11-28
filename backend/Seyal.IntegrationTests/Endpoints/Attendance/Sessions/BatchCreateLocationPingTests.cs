using System.Net;
using FastEndpoints;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class BatchCreateLocationPingTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchCreateLocationPing_ValidInSessionPings_BuffersOnlyEligiblePoints()
    {
        var checkIn = DateTime.UtcNow.AddMinutes(-10);
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            Date = DateOnly.FromDateTime(checkIn), CheckIn = checkIn
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var batch = new Mock<IBatch>();
        batch.Setup(b => b.ListRightPushAsync(
                 It.IsAny<RedisKey>(),
                 It.IsAny<RedisValue[]>(),
                 When.Always,
                 CommandFlags.None))
             .ReturnsAsync(2);
        batch.Setup(b => b.SortedSetAddAsync(
                 It.IsAny<RedisKey>(),
                 It.IsAny<RedisValue>(),
                 It.IsAny<double>(),
                 SortedSetWhen.Always,
                 CommandFlags.None))
             .ReturnsAsync(true);
        batch.Setup(b => b.KeyExpireAsync(It.IsAny<RedisKey>(), It.IsAny<TimeSpan?>(), CommandFlags.None))
             .ReturnsAsync(true);
        RedisDbMock.Setup(db => db.CreateBatch(It.IsAny<object?>())).Returns(batch.Object);

        var request = new BatchCreateLocationPingRequest
        {
            Pings =
            [
                new() { Lat = 12.90, Lng = 77.50, RecordedAtUtc = checkIn.AddMinutes(-1) },
                new() { Lat = 12.91, Lng = 77.51, AccuracyMeters = 5, RecordedAtUtc = checkIn.AddMinutes(2) },
                new() { Lat = 12.92, Lng = 77.52, RecordedAtUtc = checkIn.AddMinutes(4) }
            ]
        };

        var client = CreateIdempotentClient();
        var (response, _) =
            await client.POSTAsync<BatchCreateLocationPingEndpoint, BatchCreateLocationPingRequest, EmptyResponse>(
                request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        batch.Verify(
            b => b.ListRightPushAsync(
                $"seyal:route:{session.Id}",
                It.Is<RedisValue[]>(values => values.Length == 2 &&
                                              values.All(v => v.ToString().Contains("RecordedAt"))),
                When.Always,
                CommandFlags.None),
            Times.Once);
        batch.Verify(
            b => b.SortedSetAddAsync(
                "seyal:route_sessions",
                session.Id.ToString(),
                checkIn.AddMinutes(4).Ticks,
                SortedSetWhen.Always,
                CommandFlags.None),
            Times.Once);
    }

    [Fact]
    public async Task BatchCreateLocationPing_WithoutSession_ReturnsNotFound()
    {
        var client = CreateIdempotentClient();
        var (response, _) =
            await client.POSTAsync<BatchCreateLocationPingEndpoint, BatchCreateLocationPingRequest, EmptyResponse>(
                new() { Pings = [new() { Lat = 12.9, Lng = 77.5, RecordedAtUtc = DateTime.UtcNow }] });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}