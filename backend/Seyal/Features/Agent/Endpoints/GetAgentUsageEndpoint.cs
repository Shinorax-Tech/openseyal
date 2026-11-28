using Seyal.Features.Agent.Models;
using Seyal.Features.Agent.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class GetAgentUsageEndpoint(IAgentRateLimitService rateLimitService, ICurrentUserService currentUser)
    : EndpointWithoutRequest<AgentUsageDto>
{
    public override void Configure()
    {
        Get("usage");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var usage = await rateLimitService.GetUsageAsync(
                        currentUser.OrganizationId!.Value,
                        currentUser.EmployeeId!.Value,
                        ct);
        await Send.OkAsync(usage, ct);
    }
}