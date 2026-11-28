using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class GetSessionsRequest : GridifyQuery { }

public class GetSessionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSessionsRequest, Paging<AgentSessionResponse>>
{
    public override void Configure()
    {
        Get("sessions");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetSessionsRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        var query = dbContext.AgentSessions
                             .AsNoTracking()
                             .Where(s => s.EmployeeId == employeeId);

        var result = await query
                           .Select(s => new AgentSessionResponse
                           {
                               DeletedAt = s.DeletedAt,
                               Id = s.Id,
                               Title = s.Title,
                               TotalTokens = s.TotalTokens,
                               MessageCount = s.MessageCount,
                               CreatedAt = s.CreatedAt,
                               ConcurrencyToken = s.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}