using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementAudienceBranchesEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<AnnouncementQuery, Paging<AnnouncementAudienceChoiceResponse>>
{
    public override void Configure()
    {
        Get("audience/branches");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementQuery req, CancellationToken ct)
    {
        var scope = user.GetScope(AppPermissions.AnnouncementsManage);
        var branchIds = scope.AllowedBranchIds.ToArray();
        var departmentIds = scope.AllowedDepartmentIds.ToArray();
        var query = db.Branches.AsNoTracking().Where(b => scope.IsGlobal ||
                                                          scope.AllowsDirectReportsOnly ||
                                                          branchIds.Contains(b.Id) ||
                                                          db.Departments.Any(d
                                                              => d.BranchId == b.Id && departmentIds.Contains(d.Id)))
                      .Select(b => new AnnouncementAudienceChoiceResponse { Id = b.Id, Name = b.Name });
        if (string.IsNullOrWhiteSpace(req.OrderBy))
            req.OrderBy = "Name,Id";
        await Send.OkAsync(await AnnouncementPaging.PageAsync(query, req, ct), ct);
    }
}