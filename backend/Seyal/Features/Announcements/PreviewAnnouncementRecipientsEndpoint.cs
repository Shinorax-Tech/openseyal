using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class PreviewAnnouncementRecipientsRequest
{
    [FromBody]
    public AnnouncementAudiencePreviewInput Audience { get; set; } = new();

    [QueryParam]
    public int Page { get; set; } = 1;

    [QueryParam]
    public int PageSize { get; set; } = 20;

    [QueryParam]
    public string? Filter { get; set; }

    [QueryParam]
    public string? OrderBy { get; set; }
}

public sealed class PreviewAnnouncementRecipientsEndpoint(AnnouncementAudienceService audience,
                                                          AnnouncementService service,
                                                          ICurrentUserService user)
    : Endpoint<PreviewAnnouncementRecipientsRequest, Paging<AnnouncementAudienceRecipientResponse>>
{
    public override void Configure()
    {
        Post("audience/preview/recipients");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(PreviewAnnouncementRecipientsRequest req, CancellationToken ct)
    {
        var input = req.Audience;
        var author = input.AnnouncementId.HasValue
                         ? (await service.FindManagedAsync(input.AnnouncementId.Value, user, ct)).AuthorEmployeeId
                         : user.EmployeeId!.Value;
        await audience.ValidateAsync(input, user.GetScope(AppPermissions.AnnouncementsManage), ct);
        var employees = await audience.RecipientsAsync(input, author, ct);
        var query = employees.AsNoTracking().Select(e => new AnnouncementAudienceRecipientResponse
        {
            EmployeeId = e.Id, Name = e.User.FirstName + " " + e.User.LastName, EmployeeCode = e.EmployeeCode,
            BranchName = e.Branch != null ? e.Branch.Name : null,
            DepartmentName = e.Department != null ? e.Department.Name : null,
            DesignationName = e.Designation != null ? e.Designation.Title : null
        });

        if (req.Page < 1 || req.PageSize < 1 || req.PageSize > 100)
            throw new ApiException(400, "PageSize must be between 1 and 100; Page must be positive.");

        var grid = new GridifyQuery
        {
            Page = req.Page, PageSize = req.PageSize, Filter = req.Filter,
            OrderBy = string.IsNullOrWhiteSpace(req.OrderBy) ? "Name,EmployeeId" : req.OrderBy
        };
        await Send.OkAsync(await AnnouncementPaging.PageAsync(query, grid, ct), ct);
    }
}