using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Notifications;
using Seyal.Features.CoreHR.Employees.Preferences;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches.Overrides;

public class UpdateBranchOverridesEndpoint(AppDbContext dbContext,
                                           INotificationResolverService resolverService)
    : Endpoint<UpdateBranchOverridesRequest, BranchOverridesResponse>
{
    public override void Configure()
    {
        Patch("branches/{id}/notification-overrides");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.BranchNotificationsManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(UpdateBranchOverridesRequest req, CancellationToken ct)
    {
        var branch = await dbContext.Branches.FirstOrDefaultAsync(b => b.Id == req.Id, ct);

        if (branch == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<Branch>(branch, req.IfMatch);

        branch.NotificationOverrides = new()
        {
            Preferences = req.Overrides.ToDictionary(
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
        await resolverService.InvalidateBranchCacheAsync(req.Id, ct);

        var response = new BranchOverridesResponse
        {
            BranchId = branch.Id,
            Overrides = branch.NotificationOverrides.Preferences.ToDictionary(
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
            ConcurrencyToken = branch.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}