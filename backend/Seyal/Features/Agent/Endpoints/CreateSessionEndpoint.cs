using Seyal.Data;
using Seyal.Domain.Entities.Agent;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class CreateSessionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : EndpointWithoutRequest<AgentSessionResponse>
{
    public override void Configure()
    {
        Post("sessions");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var session = new AgentSession
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            EmployeeId = currentUser.EmployeeId!.Value,
            Title = "New Chat",
            Messages = []
        };

        dbContext.AgentSessions.Add(session);
        await dbContext.SaveChangesAsync(ct);

        var response = new AgentSessionResponse
        {
            DeletedAt = session.DeletedAt,
            Id = session.Id,
            Title = session.Title,
            TotalTokens = session.TotalTokens,
            MessageCount = session.MessageCount,
            CreatedAt = session.CreatedAt,
            ConcurrencyToken = session.xmin.ToString()
        };

        await Send.CreatedAtAsync<GetSessionEndpoint>(new { id = session.Id }, response, cancellation: ct);
    }
}