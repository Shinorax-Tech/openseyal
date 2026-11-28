using Seyal.Data;
using Seyal.Domain.Entities.Agent;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class DeleteSessionRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteSessionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteSessionRequest>
{
    public override void Configure()
    {
        Delete("sessions/{id}");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(DeleteSessionRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        var session = await dbContext.AgentSessions
                                     .FirstOrDefaultAsync(s => s.Id == req.Id && s.EmployeeId == employeeId, ct);

        if (session == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<AgentSession>(session, req.IfMatch);

        dbContext.AgentSessions.Remove(session);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}