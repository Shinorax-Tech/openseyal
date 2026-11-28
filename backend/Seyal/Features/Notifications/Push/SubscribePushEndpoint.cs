using FluentValidation;
using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Push;

public class SubscribePushRequest
{
    public string Endpoint { get; set; } = string.Empty;
    public string P256dh { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
}

public class SubscribePushValidator : Validator<SubscribePushRequest>
{
    public SubscribePushValidator()
    {
        RuleFor(x => x.Endpoint).NotEmpty().MaximumLength(2048);
        RuleFor(x => x.P256dh).NotEmpty().MaximumLength(512);
        RuleFor(x => x.Auth).NotEmpty().MaximumLength(256);
        RuleFor(x => x.DeviceName).MaximumLength(256);
    }
}

public class SubscribePushEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<SubscribePushRequest>
{
    public override void Configure()
    {
        Post("subscribe");
        Group<PushGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(SubscribePushRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        // Upsert based on the unique browser endpoint URL
        var subscription = await dbContext.PushSubscriptions
                                          .FirstOrDefaultAsync(s => s.Endpoint == req.Endpoint, ct);

        if (subscription == null)
        {
            subscription = new()
            {
                OrganizationId = organizationId,
                EmployeeId = employeeId,
                Endpoint = req.Endpoint,
                P256dh = req.P256dh,
                Auth = req.Auth,
                DeviceName = req.DeviceName
            };
            dbContext.PushSubscriptions.Add(subscription);
        }
        else
        {
            // If another user logged in on the same browser, re-assign the device to the new employee
            subscription.OrganizationId = organizationId;
            subscription.EmployeeId = employeeId;
            subscription.P256dh = req.P256dh;
            subscription.Auth = req.Auth;
            subscription.DeviceName = req.DeviceName ?? subscription.DeviceName;
        }

        await dbContext.SaveChangesAsync(ct);
        await Send.OkAsync(cancellation: ct);
    }
}