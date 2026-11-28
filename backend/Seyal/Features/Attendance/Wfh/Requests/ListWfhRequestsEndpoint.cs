using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Wfh;

public class ListWfhRequestsEndpoint(AppDbContext db,
                                     ICurrentUserService user,
                                     IStorageService storageService)
    : Endpoint<WfhListQuery, Paging<WfhRequestResponse>>
{
    public override void Configure()
    {
        Get("requests");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(WfhListQuery r, CancellationToken ct)
    {
        var query = db.WfhRequests.AuthorizeAnyScope(
            user,
            [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
            true,
            true,
            includeApprovals: true).AsNoTracking();
        var result = await WfhRequestQueries.Project(query, storageService.PublicCdnPrefix)
                                            .WithApprovalCapabilities(user).Actionable(r.ActionableOnly)
                                            .GridifyAsync(r, ct);
        await WfhResponseNames.PopulateAsync(db, result.Data, ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, result), ct);
    }
}