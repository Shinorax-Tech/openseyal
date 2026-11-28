using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Notifications;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees.Preferences;

public class UpdateEmployeePreferencesEndpoint(AppDbContext dbContext,
                                               ICurrentUserService currentUser,
                                               INotificationResolverService resolverService)
    : Endpoint<UpdateEmployeePreferencesRequest, NotificationPreferencesResponse>
{
    public override void Configure()
    {
        Patch("employees/{id}/notification-preferences");
        Group<CoreHRGroup>();
    }

    public override async Task HandleAsync(UpdateEmployeePreferencesRequest req, CancellationToken ct)
    {
        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.EmployeesManage);
        var isSelf = currentUser.EmployeeId == req.Id;

        if (!hasManagePermission && !isSelf)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var employee = await dbContext.Employees.AuthorizeScope(currentUser, AppPermissions.EmployeesManage, true)
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(employee, req.IfMatch);

        employee.NotificationPreferences = new()
        {
            Preferences = req.Preferences.ToDictionary(
                kvp => kvp.Key,
                kvp => new ChannelPreferences
                {
                    Email = kvp.Value.Email,
                    PushApi = kvp.Value.PushApi,
                    Sms = kvp.Value.Sms,
                    InApp = kvp.Value.InApp,
                    WhatsApp = kvp.Value.WhatsApp
                },
                StringComparer.OrdinalIgnoreCase)
        };

        await dbContext.SaveChangesAsync(ct);

        // Invalidate Redis Cache
        await resolverService.InvalidateEmployeeCacheAsync(req.Id, ct);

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