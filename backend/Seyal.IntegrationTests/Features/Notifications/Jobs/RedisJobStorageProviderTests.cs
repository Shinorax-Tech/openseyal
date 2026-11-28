using System.Text.Json;
using FastEndpoints;
using Moq;
using Seyal.Features.Notifications.Jobs;
using Shouldly;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.Features.Notifications.Jobs;

public class RedisJobStorageProviderTests
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task GetNextBatchAsync_GhostJobs_ExecutesBatchBeforeAwaitingAllRemovals(bool cleanupFails)
    {
        const string queueId = "test-queue";
        var now = new DateTimeOffset(2040, 2, 3, 4, 5, 6, TimeSpan.Zero);
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(now);
        RedisKey processingKey = $"seyal:jobs:system:processing:{queueId}";
        var validId = Guid.NewGuid();
        var ghostIds = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid().ToString()).ToArray();
        var claimedIds = new[] { validId.ToString() }.Concat(ghostIds).ToArray();
        var validRecord = new SystemJobRecord
        {
            QueueID = queueId,
            TrackingID = validId,
            CommandType = typeof(string).AssemblyQualifiedName!,
            CommandJson = JsonSerializer.Serialize("test command")
        };
        var invalidTypeRecord = new SystemJobRecord { CommandType = "Missing.Command.Type" };
        RedisValue[] payloads =
        [
            JsonSerializer.Serialize(validRecord),
            RedisValue.Null,
            "null",
            JsonSerializer.Serialize(invalidTypeRecord)
        ];

        var db = new Mock<IDatabase>(MockBehavior.Strict);
        var redis = new Mock<IConnectionMultiplexer>(MockBehavior.Strict);
        var batch = new Mock<IBatch>(MockBehavior.Strict);
        redis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object?>())).Returns(db.Object);
        db.Setup(d => d.ScriptEvaluateAsync(
              It.IsAny<string>(),
              It.Is<RedisKey[]>(keys => keys.SequenceEqual(
                  new RedisKey[]
                      { $"seyal:jobs:system:pending:{queueId}", processingKey })),
              It.Is<RedisValue[]>(args =>
                  (long)args[0] == now.UtcDateTime.Ticks &&
                  (long)args[1] == now.UtcDateTime.AddMinutes(2).Ticks &&
                  (int)args[2] == claimedIds.Length),
              CommandFlags.None))
          .ReturnsAsync(RedisResult.Create(claimedIds.Select(id => (RedisValue)id).ToArray()));
        db.Setup(d => d.StringGetAsync(
              It.Is<RedisKey[]>(keys => keys.SequenceEqual(
                  claimedIds.Select(id => (RedisKey)$"seyal:jobs:system:data:{id}"))),
              CommandFlags.None))
          .ReturnsAsync(payloads);
        db.Setup(d => d.CreateBatch(It.IsAny<object?>())).Returns(batch.Object);

        var completions = ghostIds.Select(_ => new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();

        for (var i = 0; i < ghostIds.Length; i++)
        {
            var ghostId = ghostIds[i];
            var completion = completions[i];
            batch.Setup(b => b.SortedSetRemoveAsync(processingKey, (RedisValue)ghostId, CommandFlags.None))
                 .Returns(completion.Task);
        }
        batch.Setup(b => b.Execute()).Callback(() =>
        {
            foreach (var ghostId in ghostIds)
            {
                batch.Verify(
                    b => b.SortedSetRemoveAsync(processingKey, (RedisValue)ghostId, CommandFlags.None),
                    Times.Once);
            }
        });

        var provider = new RedisJobStorageProvider(redis.Object, clock.Object);

        // FastEndpoints populates these properties internally when polling a queue.
        object search = new PendingJobSearchParams<SystemJobRecord>();
        var searchType = search.GetType();
        searchType.GetProperty(nameof(PendingJobSearchParams<SystemJobRecord>.QueueID))!.SetValue(search, queueId);
        searchType.GetProperty(nameof(PendingJobSearchParams<SystemJobRecord>.Limit))!.SetValue(
            search,
            claimedIds.Length);
        searchType.GetProperty(nameof(PendingJobSearchParams<SystemJobRecord>.ExecutionTimeLimit))!
                  .SetValue(search, TimeSpan.FromMinutes(1));
        var fetchTask = provider.GetNextBatchAsync((PendingJobSearchParams<SystemJobRecord>)search);

        batch.Verify(b => b.Execute(), Times.Once);
        fetchTask.IsCompleted.ShouldBeFalse();
        completions[0].SetResult(true);
        completions[1].SetResult(true);
        fetchTask.IsCompleted.ShouldBeFalse();

        if (cleanupFails)
        {
            var error = new InvalidOperationException("Cleanup failed");
            completions[2].SetException(error);
            var actual = await Should.ThrowAsync<InvalidOperationException>(()
                             => fetchTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            actual.ShouldBeSameAs(error);
        }
        else
        {
            completions[2].SetResult(true);
            var records = await fetchTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            records.Count.ShouldBe(1);
            records.Single().TrackingID.ShouldBe(validId);
            records.Single().Command.ShouldBe("test command");
        }
    }
}