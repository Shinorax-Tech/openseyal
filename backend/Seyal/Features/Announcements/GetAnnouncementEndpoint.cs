using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementEndpoint(AnnouncementAudienceService audience,
                                            AnnouncementService service,
                                            ICurrentUserService user)
    : Endpoint<AnnouncementIdRequest, AnnouncementResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<AnnouncementsGroup>();
        ClaimsAll("organization_id", "employee_id");
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
    }

    public override async Task HandleAsync(AnnouncementIdRequest req, CancellationToken ct)
    {
        var query = audience.Managed(user);
        var response = await query.AsNoTracking().Where(a => a.Id == req.Id)
                                  .Select(AnnouncementResponse.Projection(user.EmployeeId!.Value, service.Now))
                                  .SingleOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await service.EnrichAsync([response], user, true, ct);
        await Send.OkAsync(response, ct);
    }
}