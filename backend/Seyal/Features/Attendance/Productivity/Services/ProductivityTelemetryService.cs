using System.Text.Json;
using Seyal.Domain.Entities;
using StackExchange.Redis;

namespace Seyal.Features.Attendance.Productivity.Services;

public class ProductivityTelemetryService(IConnectionMultiplexer redis) : IProductivityTelemetryService
{
    private static readonly TimeSpan _keyExpiry = TimeSpan.FromHours(48);
    private readonly IDatabase _db = redis.GetDatabase();

    public async Task TrackAppUsageAsync(Guid employeeId, DateOnly date, Dictionary<string, int> appUsageBatch)
    {
        if (appUsageBatch.Count == 0)
            return;

        var key = GetAppUsageKey(employeeId, date);
        var hashEntries = appUsageBatch
                          .Select(x => new HashEntry(x.Key, x.Value))
                          .ToArray();

        var batch = _db.CreateBatch();
        var tasks = new List<Task>(hashEntries.Length + 1);

        foreach (var entry in hashEntries)
            tasks.Add(batch.HashIncrementAsync(key, entry.Name, (long)entry.Value));

        tasks.Add(batch.KeyExpireAsync(key, _keyExpiry));

        batch.Execute();
        await Task.WhenAll(tasks);
    }

    public async Task TrackIdlePeriodsAsync(Guid employeeId, DateOnly date, List<IdlePeriodRecord> idlePeriods)
    {
        if (idlePeriods.Count == 0)
            return;

        var key = GetIdleTimeKey(employeeId, date);
        var listValues = idlePeriods
                         .Select(x => (RedisValue)JsonSerializer.Serialize(x))
                         .ToArray();

        await _db.ListRightPushAsync(key, listValues);
        await _db.KeyExpireAsync(key, _keyExpiry);
    }

    public async Task<(Dictionary<string, int> AppUsage, List<IdlePeriodRecord> IdlePeriods)>
        GetAndClearDailyTelemetryAsync(Guid employeeId, DateOnly date)
    {
        var appKey = GetAppUsageKey(employeeId, date);
        var idleKey = GetIdleTimeKey(employeeId, date);

        var processingAppKey = (RedisKey)$"{appKey}:processing";
        var processingIdleKey = (RedisKey)$"{idleKey}:processing";

        if (await _db.KeyExistsAsync(appKey))
            await _db.KeyRenameAsync(appKey, processingAppKey);

        if (await _db.KeyExistsAsync(idleKey))
            await _db.KeyRenameAsync(idleKey, processingIdleKey);

        var hashEntries = await _db.HashGetAllAsync(processingAppKey);
        var appUsage = new Dictionary<string, int>();

        foreach (var entry in hashEntries)
        {
            if (entry.Value.TryParse(out int seconds))
                appUsage[entry.Name.ToString()] = seconds;
        }

        var listValues = await _db.ListRangeAsync(processingIdleKey);
        var idlePeriods = new List<IdlePeriodRecord>();

        foreach (var value in listValues)
        {
            if (value.HasValue)
            {
                var record = JsonSerializer.Deserialize<IdlePeriodRecord>(value.ToString());
                if (record != null)
                    idlePeriods.Add(record);
            }
        }

        // Clean up the keys now that we've read them
        await _db.KeyDeleteAsync(new[] { processingAppKey, processingIdleKey });

        return (appUsage, idlePeriods);
    }

    private static string GetAppUsageKey(Guid employeeId, DateOnly date)
        => $"seyal:prod:apps:{employeeId}:{date:yyyyMMdd}";

    private static string GetIdleTimeKey(Guid employeeId, DateOnly date)
        => $"seyal:prod:idle:{employeeId}:{date:yyyyMMdd}";
}