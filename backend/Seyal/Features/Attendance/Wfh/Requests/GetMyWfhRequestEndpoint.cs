using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Wfh;

public class GetMyWfhRequestEndpoint(AppDbContext db,
                                     ICurrentUserService user,
                                     IStorageService storageService)
    : Endpoint<WfhIdRequest, WfhRequestResponse>
{
    public override void Configure()
    {
        Get("requests/me/{id}");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(WfhIdRequest r, CancellationToken ct)
    {
        var request = await db.WfhRequests.AuthorizeScope(user, "", true)
                              .AsNoTracking().Include(x => x.Employee).ThenInclude(e => e.ProfileImage)
                              .Include(x => x.Employee).ThenInclude(e => e.User)
                              .Include(x => x.Employee).ThenInclude(e => e.Branch)
                              .Include(x => x.Employee).ThenInclude(e => e.Department)
                              .FirstOrDefaultAsync(x => x.Id == r.Id && x.EmployeeId == user.EmployeeId, ct);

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