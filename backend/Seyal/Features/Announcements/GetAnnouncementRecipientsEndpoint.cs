using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementRecipientsRequest : GridifyQuery
{
    public Guid Id { get; set; }
}

public sealed class GetAnnouncementRecipientsEndpoint(AnnouncementService service,
                                                      AnnouncementRecipientQueries recipients,
                                                      ICurrentUserService user)
    : Endpoint<GetAnnouncementRecipientsRequest, Paging<AnnouncementRecipientResponse>>
{
    public override void Configure()
    {
        Get("{id}/recipients");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetAnnouncementRecipientsRequest req, CancellationToken ct)
    {
        var a = await service.FindManagedAsync(req.Id, user, ct);
        var query = await recipients.QueryAsync(AnnouncementAudienceService.Input(a), a.AuthorEmployeeId, a.Id, ct);
        if (string.IsNullOrWhiteSpace(req.OrderBy))
            req.OrderBy = "Name,EmployeeId";
        await Send.OkAsync(await AnnouncementPaging.PageAsync(query, req, ct), ct);
    }
}