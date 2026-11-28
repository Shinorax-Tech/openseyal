using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Wfh;

public class GetWfhRequestEndpoint(AppDbContext db,
                                   ICurrentUserService user,
                                   IStorageService storageService)
    : Endpoint<WfhIdRequest, WfhRequestResponse>
{
    public override void Configure()
    {
        Get("requests/{id}");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(WfhIdRequest req, CancellationToken ct)
    {
        var request = await db.WfhRequests.AuthorizeAnyScope(
                                  user,
                                  [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
                                  true,
                                  true,
                                  includeApprovals: true).AsNoTracking()
                              .Include(r => r.Employee).ThenInclude(e => e.ProfileImage)
                              .Include(r => r.Employee).ThenInclude(e => e.User)
                              .Include(r => r.Employee).ThenInclude(e => e.Branch)
                              .Include(r => r.Employee).ThenInclude(e => e.Department)
                              .FirstOrDefaultAsync(
                                  r => r.Id == req.Id,
                                  ct);

        if (request == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = WfhRequestResponse.From(
            request,
            storageService.GetPublicUrl(request.Employee.ProfileImage?.ObjectKey));
        await WfhResponseNames.PopulateAsync(db, [response], ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}