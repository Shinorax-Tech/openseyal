using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class ArchiveAnnouncementEndpoint(AnnouncementService service, AppDbContext db, ICurrentUserService user)
    : AnnouncementActionEndpoint<AnnouncementActionRequest>(service, db, user)
{
    protected override string Action => "archive";

    public override void Configure()
    {
        Post("{id}/archive");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }
}