using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Wfh;

public class ListMyWfhRequestsEndpoint(AppDbContext db,
                                       ICurrentUserService user,
                                       IStorageService storageService)
    : Endpoint<WfhListQuery, Paging<WfhRequestResponse>>
{
    public override void Configure()
    {
        Get("requests/me");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(WfhListQuery r, CancellationToken ct)
    {
        var result = await WfhRequestQueries.Project(
                                                db.WfhRequests.AuthorizeScope(user, "", true)
                                                  .AsNoTracking()
                                                  .Where(x => x.EmployeeId == user.EmployeeId),
                                                storageService.PublicCdnPrefix)
                                            .WithApprovalCapabilities(user)
                                            .GridifyAsync(r, ct);
        await WfhResponseNames.PopulateAsync(db, result.Data, ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, result), ct);
    }
}