using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class PreviewAnnouncementAudienceEndpoint(AnnouncementAudienceService audience,
                                                        AnnouncementService service,
                                                        ICurrentUserService user)
    : Endpoint<AnnouncementAudiencePreviewInput, AnnouncementAudiencePreviewResponse>
{
    public override void Configure()
    {
        Post("audience/preview");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementAudiencePreviewInput req, CancellationToken ct)
    {
        var author = req.AnnouncementId.HasValue
                         ? (await service.FindManagedAsync(req.AnnouncementId.Value, user, ct)).AuthorEmployeeId
                         : user.EmployeeId!.Value;
        await audience.ValidateAsync(req, user.GetScope(AppPermissions.AnnouncementsManage), ct);
        var recipients = await audience.RecipientsAsync(req, author, ct);
        var counts = new List<AnnouncementAudienceGroupCount>();

        for (var index = 0; index < req.AudienceGroups.Length; index++)
        {
            var group = await audience.RecipientsAsync(
                            new() { AudienceGroups = [req.AudienceGroups[index]] },
                            author,
                            ct);
            counts.Add(new(index, await group.CountAsync(ct)));
        }
        await Send.OkAsync(new(await recipients.CountAsync(ct), counts.ToArray()), ct);
    }
}