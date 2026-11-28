using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class UpdateAnnouncementRequest : AnnouncementInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public sealed class UpdateAnnouncementEndpoint(AnnouncementService service, AppDbContext db, ICurrentUserService user)
    : Endpoint<UpdateAnnouncementRequest, AnnouncementResponse>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateAnnouncementRequest req, CancellationToken ct)
    {
        var a = await service.UpdateAsync(req.Id, req.IfMatch, req, user, ct);
        var response = await db.Announcements.Where(x => x.Id == a.Id)
                               .Select(AnnouncementResponse.Projection(user.EmployeeId!.Value, service.Now))
                               .SingleAsync(ct);
        await service.EnrichAsync([response], user, true, ct);
        await Send.OkAsync(response, ct);
    }
}