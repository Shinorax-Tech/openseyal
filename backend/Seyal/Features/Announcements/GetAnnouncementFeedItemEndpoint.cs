using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementFeedItemEndpoint(AnnouncementAudienceService audience,
                                                    AnnouncementService service,
                                                    ICurrentUserService user)
    : Endpoint<AnnouncementIdRequest, AnnouncementResponse>
{
    public override void Configure()
    {
        Get("feed/{id}");
        Group<AnnouncementsGroup>();
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementIdRequest req, CancellationToken ct)
    {
        var query = await audience.FeedAsync(user.EmployeeId!.Value, service.Now, ct);
        var response = await query.AsNoTracking().Where(a => a.Id == req.Id)
                                  .Select(AnnouncementResponse.Projection(user.EmployeeId!.Value, service.Now))
                                  .SingleOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await service.EnrichAsync([response], user, false, ct);
        await Send.OkAsync(response, ct);
    }
}