using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees.Preferences;

public class GetEmployeePreferencesRequest
{
    public Guid Id { get; set; }
}

public class GetEmployeePreferencesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetEmployeePreferencesRequest, NotificationPreferencesResponse>
{
    public override void Configure()
    {
        Get("employees/{id}/notification-preferences");
        Group<CoreHRGroup>();
    }

    public override async Task HandleAsync(GetEmployeePreferencesRequest req, CancellationToken ct)
    {
        var hasReadPermission = HttpContext.User.HasClaim("permissions", AppPermissions.EmployeesRead);
        var isSelf = currentUser.EmployeeId == req.Id;

        if (!hasReadPermission && !isSelf)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var employee = await dbContext.Employees.AuthorizeScope(currentUser, AppPermissions.EmployeesRead, true)
                                      .AsNoTracking()
                                      .Where(e => e.Id == req.Id)
                                      .Select(e => new { e.Id, e.NotificationPreferences, e.xmin })
                                      .FirstOrDefaultAsync(ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new NotificationPreferencesResponse
        {
            EmployeeId = employee.Id,
            Preferences = employee.NotificationPreferences.Preferences.ToDictionary(
                kvp => kvp.Key,
                kvp => new ChannelPreferenceDto
                {
                    Email = kvp.Value.Email,
                    PushApi = kvp.Value.PushApi,
                    Sms = kvp.Value.Sms,
                    InApp = kvp.Value.InApp,
                    WhatsApp = kvp.Value.WhatsApp
                },
                StringComparer.OrdinalIgnoreCase),
            ConcurrencyToken = employee.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}