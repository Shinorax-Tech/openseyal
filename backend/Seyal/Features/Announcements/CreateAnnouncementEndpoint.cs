using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class CreateAnnouncementRequest : AnnouncementInput { }

public sealed class CreateAnnouncementEndpoint(AnnouncementService service, AppDbContext db, ICurrentUserService user)
    : Endpoint<CreateAnnouncementRequest, AnnouncementResponse>
{
    public override void Configure()
    {
        Post("");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
        Description(b => b.ClearDefaultProduces(200).Produces<AnnouncementResponse>(201));
    }

    public override async Task HandleAsync(CreateAnnouncementRequest req, CancellationToken ct)
    {
        var a = await service.CreateAsync(req, user, ct);
        var response = await db.Announcements.Where(x => x.Id == a.Id)
                               .Select(AnnouncementResponse.Projection(user.EmployeeId!.Value, service.Now))
                               .SingleAsync(ct);
        await service.EnrichAsync([response], user, true, ct);
        HttpContext.Response.Headers.Location = $"/api/v1/announcements/{a.Id}";
        await Send.ResponseAsync(response, 201, ct);
    }
}