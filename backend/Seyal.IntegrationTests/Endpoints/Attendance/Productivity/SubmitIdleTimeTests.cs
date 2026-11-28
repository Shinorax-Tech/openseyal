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

public class SubmitIdleTimeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task SubmitIdleTime_ValidPayload_ReturnsOk()
    {
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();
        var targetDate = DateOnly.FromDateTime(now.UtcDateTime);

        var request = new SubmitIdleTimeRequest
        {
            TargetDate = targetDate,
            IdlePeriods = new()
            {
                new() { Start = now.AddMinutes(-30).UtcDateTime, End = now.AddMinutes(-20).UtcDateTime },
                new() { Start = now.AddMinutes(-10).UtcDateTime, End = now.UtcDateTime }
            }
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubmitIdleTimeEndpoint, SubmitIdleTimeRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var expectedKey = $"seyal:prod:idle:{DefaultEmployeeId}:{targetDate:yyyyMMdd}";
        RedisDbMock.Verify(
            db => db.ListRightPushAsync(
                expectedKey,
                It.Is<RedisValue[]>(arr =>
                    arr.Length == 2 && arr[0].ToString().Contains("Start") && arr[1].ToString().Contains("End")),
                When.Always,
                CommandFlags.None),
            Times.Once);
    }

    [Fact]
    public async Task SubmitIdleTime_EmptyPeriods_ReturnsBadRequest()
    {
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();
        var targetDate = DateOnly.FromDateTime(now.UtcDateTime);

        var request = new SubmitIdleTimeRequest
        {
            TargetDate = targetDate,
            IdlePeriods = new()
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubmitIdleTimeEndpoint, SubmitIdleTimeRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ToLower().ShouldContain("empty");

        RedisDbMock.Verify(
            db => db.ListRightPushAsync(
                It.IsAny<RedisKey>(),
                It.IsAny<RedisValue[]>(),
                CommandFlags.None),
            Times.Never);
    }

    [Fact]
    public async Task SubmitIdleTime_InvalidPeriodRange_ReturnsBadRequest()
    {
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();
        var targetDate = DateOnly.FromDateTime(now.UtcDateTime);

        var request = new SubmitIdleTimeRequest
        {
            TargetDate = targetDate,
            IdlePeriods = new()
            {
                new() { Start = now.UtcDateTime, End = now.AddMinutes(-10).UtcDateTime }
            }
        };

        var client = CreateIdempotentClient();
        var (rsp, _) = await client.POSTAsync<SubmitIdleTimeEndpoint, SubmitIdleTimeRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ToLower().ShouldContain("strictly less than");

        RedisDbMock.Verify(
            db => db.ListRightPushAsync(
                It.IsAny<RedisKey>(),
                It.IsAny<RedisValue[]>(),
                CommandFlags.None),
            Times.Never);
    }
}