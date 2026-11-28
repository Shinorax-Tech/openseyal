using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities.Agent;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

public class UpdateSessionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
}

public class UpdateSessionValidator : Validator<UpdateSessionRequest>
{
    public UpdateSessionValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header is required.");
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title cannot be empty.")
            .MaximumLength(100).WithMessage("Title cannot exceed 100 characters.");
    }
}

public class UpdateSessionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateSessionRequest, AgentSessionResponse>
{
    public override void Configure()
    {
        Patch("sessions/{id}");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateSessionRequest req, CancellationToken ct)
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

        session.Title = req.Title;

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

        await Send.OkAsync(response, ct);
    }
}