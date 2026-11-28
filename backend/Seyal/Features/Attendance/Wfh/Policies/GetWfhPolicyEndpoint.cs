using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class GetWfhPolicyRequest : WfhIdRequest
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetWfhPolicyEndpoint(AppDbContext db,
                                  ICurrentUserService currentUser) : Endpoint<GetWfhPolicyRequest, WfhPolicyResponse>
{
    public override void Configure()
    {
        Get("policies/{id}");
        Group<WfhGroup>();
        Policies(AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetWfhPolicyRequest r, CancellationToken ct)
    {
        var query = db.WfhPolicies
                      .AuthorizeScope(currentUser, AppPermissions.AttendanceRead, false, false, true)
                      .AsNoTracking();
        if (r.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var p = await query.Include(p => p.Branch).FirstOrDefaultAsync(p => p.Id == r.Id, ct);

        if (p == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        var response = WfhPolicyResponse.From(p);
        await Send.OkAsync(response, ct);
    }
}