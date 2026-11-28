using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.CoreHR.Employees.Preferences;

namespace Seyal.Features.CoreHR.Branches.Overrides;

public class GetBranchOverridesRequest
{
    public Guid Id { get; set; }
}

public class GetBranchOverridesEndpoint(AppDbContext dbContext)
    : Endpoint<GetBranchOverridesRequest, BranchOverridesResponse>
{
    public override void Configure()
    {
        Get("branches/{id}/notification-overrides");
        Group<CoreHRGroup>();
        Policies(
            AppPermissions.BranchNotificationsManage,
            AppPermissions.OrganizationManage,
            AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetBranchOverridesRequest req, CancellationToken ct)
    {
        var branch = await dbContext.Branches
                                    .AsNoTracking()
                                    .Where(b => b.Id == req.Id)
                                    .Select(b => new { b.Id, b.NotificationOverrides, b.xmin })
                                    .FirstOrDefaultAsync(ct);

        if (branch == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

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