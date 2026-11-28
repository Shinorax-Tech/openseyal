using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class AnnouncementDesignationChoiceResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
}

public sealed class GetAnnouncementAudienceDesignationsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<AnnouncementQuery, Paging<AnnouncementDesignationChoiceResponse>>
{
    public override void Configure()
    {
        Get("audience/designations");
        Group<AnnouncementsGroup>();
        Definition.RequirePermission(AppPermissions.AnnouncementsManage);
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementQuery req, CancellationToken ct)
    {
        var scope = user.GetScope(AppPermissions.AnnouncementsManage);
        var branches = scope.AllowedBranchIds.ToArray();
        var departments = scope.AllowedDepartmentIds.ToArray();
        var query = db.Designations.AsNoTracking().Where(d => d.Department.DeletedAt == null &&
                                                              (scope.IsGlobal ||
                                                               scope.AllowsDirectReportsOnly ||
                                                               branches.Contains(d.Department.BranchId) ||
                                                               departments.Contains(d.DepartmentId)))
                      .Select(d => new AnnouncementDesignationChoiceResponse
                      {
                          Id = d.Id, Name = d.Title, DepartmentId = d.DepartmentId, BranchId = d.Department.BranchId,
                          BranchName = d.Department.Branch.Name, DepartmentName = d.Department.Name
                      });
        if (string.IsNullOrWhiteSpace(req.OrderBy))
            req.OrderBy = "Name,Id";
        await Send.OkAsync(await AnnouncementPaging.PageAsync(query, req, ct), ct);
    }
}