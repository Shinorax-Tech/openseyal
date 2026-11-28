using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class AcknowledgeAnnouncementEndpoint(AnnouncementService service, ICurrentUserService user)
    : Endpoint<AnnouncementActionRequest, AnnouncementReceiptResponse>
{
    public override void Configure()
    {
        Post("{id}/acknowledge");
        Group<AnnouncementsGroup>();
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementActionRequest req, CancellationToken ct)
    {
        var r = await service.ReceiptAsync(req.Id, req.IfMatch, true, user.EmployeeId!.Value, ct);
        await Send.OkAsync(new(r.AnnouncementId, r.ReadAt, r.AcknowledgedAt, r.xmin.ToString()), ct);
    }
}