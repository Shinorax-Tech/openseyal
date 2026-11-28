using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementStatsEndpoint(AnnouncementService service,
                                                 AnnouncementRecipientQueries recipients,
                                                 ICurrentUserService user)
    : Endpoint<AnnouncementIdRequest, AnnouncementStatsResponse>
{
    public override void Configure()
    {
        Get("{id}/acknowledgments");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementIdRequest req, CancellationToken ct)
    {
        var a = await service.FindManagedAsync(req.Id, user, ct);
        var query = await recipients.QueryAsync(AnnouncementAudienceService.Input(a), a.AuthorEmployeeId, a.Id, ct);
        var totals = await query.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(), Read = g.Count(r => r.IsRead), Acknowledged = g.Count(r => r.IsAcknowledged)
        }).SingleOrDefaultAsync(ct);
        var total = totals?.Total ?? 0;
        var read = totals?.Read ?? 0;
        var ack = totals?.Acknowledged ?? 0;
        await Send.OkAsync(
            new(
                total,
                read,
                ack,
                total - read,
                a.RequiresAcknowledgment ? total - ack : 0,
                total == 0 ? 0 : Math.Round(100m * read / total, 2),
                total == 0 ? 0 : Math.Round(100m * ack / total, 2),
                a.RequiresAcknowledgment),
            ct);
    }
}