using Seyal.Features.Agent.Models;

namespace Seyal.Features.Agent.Services;

public interface IAgentRateLimitService
{
    Task<AgentRateLimitResult> CheckAndRecordUsageAsync(Guid organizationId,
                                                        Guid employeeId,
                                                        CancellationToken ct = default);

    Task<AgentUsageDto> GetUsageAsync(Guid organizationId, Guid employeeId, CancellationToken ct = default);
}

public sealed record AgentRateLimitResult(bool IsAllowed)
{
    public static AgentRateLimitResult Allowed { get; } = new(true);
    public string Reason => string.Empty;
}

public sealed class AgentRateLimitService : IAgentRateLimitService
{
    public Task<AgentRateLimitResult> CheckAndRecordUsageAsync(Guid organizationId,
                                                               Guid employeeId,
                                                               CancellationToken ct = default)
        => Task.FromResult(AgentRateLimitResult.Allowed);

    public Task<AgentUsageDto> GetUsageAsync(Guid organizationId,
                                             Guid employeeId,
                                             CancellationToken ct = default)
        => Task.FromResult(new AgentUsageDto());
}