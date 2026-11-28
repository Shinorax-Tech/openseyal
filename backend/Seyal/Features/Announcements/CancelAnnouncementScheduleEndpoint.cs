using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class CancelAnnouncementScheduleEndpoint(AnnouncementService service,
                                                       AppDbContext db,
                                                       ICurrentUserService user)
    : AnnouncementActionEndpoint<AnnouncementActionRequest>(service, db, user)
{
    protected override string Action => "cancel-schedule";

    public override void Configure()
    {
        Post("{id}/cancel-schedule");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }
}