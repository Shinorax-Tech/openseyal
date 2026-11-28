using System.Net;
using FastEndpoints;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Features.Attendance.Productivity;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Productivity;

public class SubmitAppUsageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task SubmitAppUsage_ValidPayload_ReturnsOk()
    {
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();
        var targetDate = DateOnly.FromDateTime(now.UtcDateTime);

        var batch = new Mock<IBatch>();
        batch.Setup(b => b.HashIncrementAsync(
                 It.IsAny<RedisKey>(),
                 It.IsAny<RedisValue>(),
                 It.IsAny<long>(),
                 CommandFlags.None))
             .ReturnsAsync(0L);
        batch.Setup(b => b.KeyExpireAsync(
                 It.IsAny<RedisKey>(),
                 It.IsAny<TimeSpan?>(),
                 ExpireWhen.Always,
                 CommandFlags.None))
             .ReturnsAsync(true);
        RedisDbMock.Setup(db => db.CreateBatch(It.IsAny<object?>())).Returns(batch.Object);

        var request = new SubmitAppUsageRequest
        {
            TargetDate = targetDate,
            AppUsage = new()
            {
                { "VSCode", 3600 },
                { "Browser", 1800 }
            }
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubmitAppUsageEndpoint, SubmitAppUsageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var expectedKey = $"seyal:prod:apps:{DefaultEmployeeId}:{targetDate:yyyyMMdd}";
        batch.Verify(
            db => db.HashIncrementAsync(
                expectedKey,
                It.Is<RedisValue>(v => v == "VSCode"),
                3600,
                CommandFlags.None),
            Times.Once);

        batch.Verify(
            db => db.HashIncrementAsync(
                expectedKey,
                It.Is<RedisValue>(v => v == "Browser"),
                1800,
                CommandFlags.None),
            Times.Once);
        batch.Verify(
            b => b.KeyExpireAsync(expectedKey, TimeSpan.FromHours(48), ExpireWhen.Always, CommandFlags.None),
            Times.Once);
        batch.Verify(b => b.Execute(), Times.Once);
    }

    [Fact]
    public async Task SubmitAppUsage_EmptyAppUsage_ReturnsBadRequest()
    {
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();
        var targetDate = DateOnly.FromDateTime(now.UtcDateTime);

        var request = new SubmitAppUsageRequest
        {
            TargetDate = targetDate,
            AppUsage = new()
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubmitAppUsageEndpoint, SubmitAppUsageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ToLower().ShouldContain("empty");

        RedisDbMock.Verify(db => db.CreateBatch(It.IsAny<object?>()), Times.Never);
    }

    [Fact]
    public async Task SubmitAppUsage_NegativeUsage_ReturnsBadRequest()
    {
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();
        var targetDate = DateOnly.FromDateTime(now.UtcDateTime);

        var request = new SubmitAppUsageRequest
        {
            TargetDate = targetDate,
            AppUsage = new()
            {
                { "VSCode", -10 }
            }
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubmitAppUsageEndpoint, SubmitAppUsageRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ToLower().ShouldContain("greater than 0");

        RedisDbMock.Verify(db => db.CreateBatch(It.IsAny<object?>()), Times.Never);
    }
}