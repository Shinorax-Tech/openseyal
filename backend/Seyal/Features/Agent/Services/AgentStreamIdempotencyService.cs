using StackExchange.Redis;

namespace Seyal.Features.Agent.Services;

public enum AgentStreamIdempotencyStatus
{
    Acquired,
    Processing,
    Completed
}

public interface IAgentStreamIdempotencyService
{
    Task<AgentStreamIdempotencyStatus> TryBeginAsync(Guid organizationId,
                                                     Guid employeeId,
                                                     Guid sessionId,
                                                     string idempotencyKey,
                                                     CancellationToken ct = default);

    Task MarkCompletedAsync(Guid organizationId, Guid employeeId, Guid sessionId, string idempotencyKey);
    Task MarkFailedAsync(Guid organizationId, Guid employeeId, Guid sessionId, string idempotencyKey);
}

public sealed class AgentStreamIdempotencyService(IConnectionMultiplexer redis) : IAgentStreamIdempotencyService
{
    private static readonly TimeSpan _keyLifetime = TimeSpan.FromHours(24);
    private readonly IDatabase _database = redis.GetDatabase();

    public async Task<AgentStreamIdempotencyStatus> TryBeginAsync(Guid organizationId,
                                                                  Guid employeeId,
                                                                  Guid sessionId,
                                                                  string idempotencyKey,
                                                                  CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var key = BuildKey(organizationId, employeeId, sessionId, idempotencyKey);
        var acquired = await _database.StringSetAsync(key, "Processing", _keyLifetime, When.NotExists);

        if (acquired)
            return AgentStreamIdempotencyStatus.Acquired;

        var status = await _database.StringGetAsync(key);

        return status == "Completed"
                   ? AgentStreamIdempotencyStatus.Completed
                   : AgentStreamIdempotencyStatus.Processing;
    }

    public Task MarkCompletedAsync(Guid organizationId, Guid employeeId, Guid sessionId, string idempotencyKey)
        => _database.StringSetAsync(
            BuildKey(organizationId, employeeId, sessionId, idempotencyKey),
            "Completed",
            _keyLifetime);

    public Task MarkFailedAsync(Guid organizationId, Guid employeeId, Guid sessionId, string idempotencyKey)
        => _database.KeyDeleteAsync(BuildKey(organizationId, employeeId, sessionId, idempotencyKey));

    private static RedisKey BuildKey(Guid organizationId, Guid employeeId, Guid sessionId, string idempotencyKey)
        => $"seyal:ai:idempotency:{organizationId}:{employeeId}:{sessionId}:{idempotencyKey}";
}