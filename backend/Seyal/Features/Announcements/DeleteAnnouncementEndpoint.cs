using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class DeleteAnnouncementEndpoint(AnnouncementService service, ICurrentUserService user)
    : Endpoint<AnnouncementActionRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
        Description(b => b.ClearDefaultProduces(200).Produces(204));
    }

    public override async Task HandleAsync(AnnouncementActionRequest req, CancellationToken ct)
    {
        await service.TransitionAsync(req.Id, req.IfMatch, "delete", null, user, ct);
        await Send.NoContentAsync(ct);
    }
}