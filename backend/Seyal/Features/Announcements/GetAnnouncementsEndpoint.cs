using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementsEndpoint(AnnouncementAudienceService audience,
                                             AnnouncementService service,
                                             ICurrentUserService user)
    : Endpoint<AnnouncementQuery, Paging<AnnouncementResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<AnnouncementsGroup>();
        ClaimsAll("organization_id", "employee_id");
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
    }

    public override async Task HandleAsync(AnnouncementQuery req, CancellationToken ct)
    {
        var query = audience.Managed(user);
        if (string.IsNullOrWhiteSpace(req.OrderBy))
            req.OrderBy = "CreatedAt desc,Id";
        var response = await AnnouncementPaging.PageAsync(
                           query.AsNoTracking().Select(
                               AnnouncementResponse.Projection(user.EmployeeId!.Value, service.Now)),
                           req,
                           ct,
                           AnnouncementPaging.Mapper());
        await service.EnrichAsync(response.Data, user, true, ct);
        await Send.OkAsync(response, ct);
    }
}