using FluentValidation;
using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Push;

public class UnsubscribePushRequest
{
    public string Endpoint { get; set; } = string.Empty;
}

public class UnsubscribePushValidator : Validator<UnsubscribePushRequest>
{
    public UnsubscribePushValidator()
    {
        RuleFor(x => x.Endpoint).NotEmpty();
    }
}

public class UnsubscribePushEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UnsubscribePushRequest>
{
    public override void Configure()
    {
        Post("unsubscribe");
        Group<PushGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UnsubscribePushRequest req, CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;

        var subscription = await dbContext.PushSubscriptions
                                          .FirstOrDefaultAsync(
                                              s => s.Endpoint == req.Endpoint && s.EmployeeId == employeeId,
                                              ct);

        if (subscription != null)
        {
            dbContext.PushSubscriptions.Remove(subscription);
            await dbContext.SaveChangesAsync(ct);
        }

        await Send.OkAsync(cancellation: ct);
    }
}