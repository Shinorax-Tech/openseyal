using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class GetSessionRequest
{
    public Guid Id { get; set; }
}

public class GetSessionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSessionRequest, AgentSessionDetailResponse>
{
    public override void Configure()
    {
        Get("sessions/{id}");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetSessionRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        var session = await dbContext.AgentSessions
                                     .AsNoTracking()
                                     .FirstOrDefaultAsync(s => s.Id == req.Id && s.EmployeeId == employeeId, ct);

        if (session == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new AgentSessionDetailResponse
        {
            Id = session.Id,
            Title = session.Title,
            TotalTokens = session.TotalTokens,
            MessageCount = session.MessageCount,
            CreatedAt = session.CreatedAt,
            ConcurrencyToken = session.xmin.ToString(),

            // Filter out system messages from UI payload if desired, but here we return all for transparency
            Messages = session.Messages
        };

        await Send.OkAsync(response, ct);
    }
}