using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class PublishAnnouncementRequest : AnnouncementActionRequest
{
    public DateTime? ScheduledFor { get; set; }
}

public sealed class PublishAnnouncementEndpoint(AnnouncementService service, AppDbContext db, ICurrentUserService user)
    : AnnouncementActionEndpoint<PublishAnnouncementRequest>(service, db, user)
{
    protected override string Action => "publish";

    protected override DateTime? Schedule(PublishAnnouncementRequest request)
        => request.ScheduledFor;

    public override void Configure()
    {
        Post("{id}/publish");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }
}