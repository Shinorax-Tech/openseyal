using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementAudienceDepartmentsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<AnnouncementQuery, Paging<AnnouncementAudienceChoiceResponse>>
{
    public override void Configure()
    {
        Get("audience/departments");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementQuery req, CancellationToken ct)
    {
        var scope = user.GetScope(AppPermissions.AnnouncementsManage);
        var branchIds = scope.AllowedBranchIds.ToArray();
        var departmentIds = scope.AllowedDepartmentIds.ToArray();
        var query = db.Departments.AsNoTracking().Where(d
                          => scope.IsGlobal ||
                             scope.AllowsDirectReportsOnly ||
                             branchIds.Contains(d.BranchId) ||
                             departmentIds.Contains(d.Id))
                      .Select(d => new AnnouncementAudienceChoiceResponse
                          { Id = d.Id, Name = d.Name, BranchId = d.BranchId, BranchName = d.Branch.Name });
        if (string.IsNullOrWhiteSpace(req.OrderBy))
            req.OrderBy = "Name,Id";
        await Send.OkAsync(await AnnouncementPaging.PageAsync(query, req, ct), ct);
    }
}