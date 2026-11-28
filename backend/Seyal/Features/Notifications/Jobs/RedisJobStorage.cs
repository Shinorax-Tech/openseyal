using System.Text.Json;
using System.Text.Json.Serialization;
using StackExchange.Redis;

namespace Seyal.Features.Notifications.Jobs;

public class SystemJobRecord : IJobStorageRecord
{
    // Custom fields to preserve type information during Redis JSON serialization
    public string CommandJson { get; set; } = string.Empty;
    public string CommandType { get; set; } = string.Empty;
    public DateTime ExecuteAfter { get; set; }
    public DateTime ExpireOn { get; set; }
    public Guid TrackingID { get; set; }
    public string QueueID { get; set; } = string.Empty;
    public bool IsComplete { get; set; }

    // Interface requirement. Ignored during standard JSON serialization to avoid complex polymorphism issues.
    [JsonIgnore]
    public object Command { get; set; } = null!;
}

public class RedisJobStorageProvider(IConnectionMultiplexer redis, TimeProvider clock)
    : IJobStorageProvider<SystemJobRecord>
{
    // The Lua script reclaims stuck jobs and claims new ones in a single atomic transaction.
    private const string GetNextBatchScript = """
                                              local stuck = redis.call('ZRANGEBYSCORE', KEYS[2], '-inf', ARGV[1])
                                              for i=1, #stuck do
                                                  redis.call('ZREM', KEYS[2], stuck[i])
                                                  redis.call('ZADD', KEYS[1], ARGV[1], stuck[i])
                                              end

                                              local pending = redis.call('ZRANGEBYSCORE', KEYS[1], '-inf', ARGV[1], 'LIMIT', '0', ARGV[3])
                                              for i=1, #pending do
                                                  redis.call('ZREM', KEYS[1], pending[i])
                                                  redis.call('ZADD', KEYS[2], ARGV[2], pending[i])
                                              end

                                              return pending
                                              """;

    // Shared serializer options to safely handle Enums and primitive variations in your Commands
    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IDatabase _db = redis.GetDatabase();

    public bool DistributedJobProcessingEnabled => true;

    public async Task StoreJobAsync(SystemJobRecord r, CancellationToken ct)
    {
        // Hydrate serialization wrappers
        r.CommandType = r.Command.GetType().AssemblyQualifiedName ?? string.Empty;
        r.CommandJson = JsonSerializer.Serialize(r.Command, _jsonOpts);

        var json = JsonSerializer.Serialize(r, _jsonOpts);

        var pendingKey = $"seyal:jobs:system:pending:{r.QueueID}";
        var dataKey = $"seyal:jobs:system:data:{r.TrackingID}";

        var batch = _db.CreateBatch();
        var setDataTask = batch.StringSetAsync(dataKey, json);
        var setZsetTask = batch.SortedSetAddAsync(pendingKey, r.TrackingID.ToString(), r.ExecuteAfter.Ticks);

        batch.Execute();
        await Task.WhenAll(setDataTask, setZsetTask);
    }

    public async Task<ICollection<SystemJobRecord>> GetNextBatchAsync(PendingJobSearchParams<SystemJobRecord> p)
    {
        var pendingKey = $"seyal:jobs:system:pending:{p.QueueID}";
        var processingKey = $"seyal:jobs:system:processing:{p.QueueID}";

        var nowTicks = clock.GetUtcNow().UtcDateTime.Ticks;
        var leaseTime = p.ExecutionTimeLimit == Timeout.InfiniteTimeSpan
                            ? TimeSpan.FromMinutes(30)
                            : p.ExecutionTimeLimit + TimeSpan.FromMinutes(1);

        var leaseExpiryTicks = nowTicks + leaseTime.Ticks;

        var keys = new RedisKey[] { pendingKey, processingKey };
        var args = new RedisValue[] { nowTicks, leaseExpiryTicks, p.Limit };

        var raw = await _db.ScriptEvaluateAsync(GetNextBatchScript, keys, args);

        if (raw.IsNull)
            return Array.Empty<SystemJobRecord>();

        var claimedIds = (RedisResult[])raw!;

        if (claimedIds.Length == 0)
            return Array.Empty<SystemJobRecord>();

        // Fetch the JSON payloads for all claimed Tracking IDs
        var dataKeys = claimedIds.Select(id => (RedisKey)$"seyal:jobs:system:data:{(string)id!}").ToArray();
        var jsonResults = await _db.StringGetAsync(dataKeys);

        var records = new List<SystemJobRecord>();
        var ghostIds = new List<string>();

        for (var i = 0; i < jsonResults.Length; i++)
        {
            var json = jsonResults[i];
            var idString = (string)claimedIds[i]!;

            if (!json.HasValue)
            {
                ghostIds.Add(idString);

                continue;
            }

            var record = JsonSerializer.Deserialize<SystemJobRecord>(json.ToString(), _jsonOpts);

            if (record == null)
            {
                ghostIds.Add(idString);

                continue;
            }

            // Restore the polymorphic Command object from the wrapper fields
            var type = Type.GetType(record.CommandType);

            if (type == null)
            {
                ghostIds.Add(idString);

                continue;
            }

            record.Command = JsonSerializer.Deserialize(record.CommandJson, type, _jsonOpts)!;
            records.Add(record);
        }

        // Cleanup
        if (ghostIds.Count <= 0)
            return records;

        var batch = _db.CreateBatch();
        var cleanupTasks = new List<Task<bool>>(ghostIds.Count);
        foreach (var ghost in ghostIds)
            cleanupTasks.Add(batch.SortedSetRemoveAsync(processingKey, ghost));
        batch.Execute();
        await Task.WhenAll(cleanupTasks);

        return records;
    }

    public async Task MarkJobAsCompleteAsync(SystemJobRecord r, CancellationToken ct)
    {
        r.IsComplete = true;
        var json = JsonSerializer.Serialize(r, _jsonOpts);

        var processingKey = $"seyal:jobs:system:processing:{r.QueueID}";
        var dataKey = $"seyal:jobs:system:data:{r.TrackingID}";

        var batch = _db.CreateBatch();

        // Update payload and set a 24-hour TTL so it self-cleans
        var setDataTask = batch.StringSetAsync(dataKey, json, TimeSpan.FromHours(24));
        var remZsetTask = batch.SortedSetRemoveAsync(processingKey, r.TrackingID.ToString());

        batch.Execute();
        await Task.WhenAll(setDataTask, remZsetTask);
    }

    public async Task OnHandlerExecutionFailureAsync(SystemJobRecord r, Exception exception, CancellationToken ct)
    {
        // FastEndpoints automatically updates r.ExecuteAfter for the retry
        var json = JsonSerializer.Serialize(r, _jsonOpts);

        var pendingKey = $"seyal:jobs:system:pending:{r.QueueID}";
        var processingKey = $"seyal:jobs:system:processing:{r.QueueID}";
        var dataKey = $"seyal:jobs:system:data:{r.TrackingID}";

        var batch = _db.CreateBatch();

        var setDataTask = batch.StringSetAsync(dataKey, json);
        var remProcessingTask = batch.SortedSetRemoveAsync(processingKey, r.TrackingID.ToString());
        var addPendingTask = batch.SortedSetAddAsync(pendingKey, r.TrackingID.ToString(), r.ExecuteAfter.Ticks);

        batch.Execute();
        await Task.WhenAll(setDataTask, remProcessingTask, addPendingTask);
    }

    public async Task CancelJobAsync(Guid trackingId, CancellationToken ct)
    {
        var dataKey = $"seyal:jobs:system:data:{trackingId}";
        var json = await _db.StringGetAsync(dataKey);

        if (!json.HasValue)
            return;

        var r = JsonSerializer.Deserialize<SystemJobRecord>(json.ToString(), _jsonOpts);

        if (r == null)
            return;

        r.IsComplete = true;
        var updatedJson = JsonSerializer.Serialize(r, _jsonOpts);

        var pendingKey = $"seyal:jobs:system:pending:{r.QueueID}";
        var processingKey = $"seyal:jobs:system:processing:{r.QueueID}";

        var batch = _db.CreateBatch();

        var setDataTask = batch.StringSetAsync(dataKey, updatedJson, TimeSpan.FromHours(24));
        var remPendingTask = batch.SortedSetRemoveAsync(pendingKey, trackingId.ToString());
        var remProcessingTask = batch.SortedSetRemoveAsync(processingKey, trackingId.ToString());

        batch.Execute();
        await Task.WhenAll(setDataTask, remPendingTask, remProcessingTask);
    }

    public Task PurgeStaleJobsAsync(StaleJobSearchParams<SystemJobRecord> p)
        => Task.CompletedTask;
}