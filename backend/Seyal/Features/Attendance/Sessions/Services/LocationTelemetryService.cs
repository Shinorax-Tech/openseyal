using System.Text.Json;
using Seyal.Domain.Entities;
using StackExchange.Redis;

namespace Seyal.Features.Attendance.Sessions.Services;

public interface ILocationTelemetryService
{
    Task TrackLocationPingsAsync(Guid sessionId, List<RoutePingRecord> pings);
    Task<List<RoutePingRecord>> GetAndClearSessionPingsAsync(Guid sessionId);
    Task<List<Guid>> GetAllTrackedSessionIdsAsync();

    Task RegisterActiveSessionAsync(Guid sessionId, DateTime checkInUtc);
    Task RemoveActiveSessionAsync(Guid sessionId);
    Task<long?> GetLastPingTicksAsync(Guid sessionId);
}

public class LocationTelemetryService(IConnectionMultiplexer redis) : ILocationTelemetryService
{
    private const string ActiveSessionsZSetKey = "seyal:route_sessions";
    private static readonly TimeSpan _keyExpiry = TimeSpan.FromDays(2);
    private readonly IDatabase _db = redis.GetDatabase();

    public async Task TrackLocationPingsAsync(Guid sessionId, List<RoutePingRecord> pings)
    {
        if (pings.Count == 0)
            return;

        var key = GetRouteKey(sessionId);
        var values = pings.Select(p => (RedisValue)JsonSerializer.Serialize(p)).ToArray();
        var latestPingTicks = pings.Max(p => p.RecordedAt).Ticks;

        var batch = _db.CreateBatch();
        var pushTask = batch.ListRightPushAsync(key, values);

        // Update the ZSET with the latest ping timestamp for stale-session monitoring
        var zsetTask = batch.SortedSetAddAsync(ActiveSessionsZSetKey, sessionId.ToString(), latestPingTicks);
        var expireTask = batch.KeyExpireAsync(key, _keyExpiry);

        batch.Execute();
        await Task.WhenAll(pushTask, zsetTask, expireTask);
    }

    public async Task<List<RoutePingRecord>> GetAndClearSessionPingsAsync(Guid sessionId)
    {
        var key = GetRouteKey(sessionId);

        // Rename key to avoid race conditions if mobile app syncs pings during the read
        var processingKey = (RedisKey)$"{key}:processing";

        if (await _db.KeyExistsAsync(key))
            await _db.KeyRenameAsync(key, processingKey);
        else
            return []; // Nothing to process

        var values = await _db.ListRangeAsync(processingKey);
        await _db.KeyDeleteAsync(processingKey);

        var result = new List<RoutePingRecord>();

        foreach (var value in values)
        {
            if (value.HasValue)
            {
                var record = JsonSerializer.Deserialize<RoutePingRecord>(value.ToString());
                if (record != null)
                    result.Add(record);
            }
        }

        return result;
    }

    public async Task<List<Guid>> GetAllTrackedSessionIdsAsync()
    {
        // Get all members regardless of score
        var members = await _db.SortedSetRangeByRankAsync(ActiveSessionsZSetKey);

        return members.Select(m => Guid.Parse(m.ToString())).ToList();
    }

    public async Task RegisterActiveSessionAsync(Guid sessionId, DateTime checkInUtc)
    {
        await _db.SortedSetAddAsync(ActiveSessionsZSetKey, sessionId.ToString(), checkInUtc.Ticks);
    }

    public async Task RemoveActiveSessionAsync(Guid sessionId)
    {
        await _db.SortedSetRemoveAsync(ActiveSessionsZSetKey, sessionId.ToString());
    }

    public async Task<long?> GetLastPingTicksAsync(Guid sessionId)
    {
        var score = await _db.SortedSetScoreAsync(ActiveSessionsZSetKey, sessionId.ToString());

        return score.HasValue ? (long)score.Value : null;
    }

    private static string GetRouteKey(Guid sessionId)
        => $"seyal:route:{sessionId}";
}