using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class DeleteWfhPolicyEndpoint(AppDbContext db,
                                     ICurrentUserService currentUser)
    : Endpoint<DeleteWfhPolicyRequest>
{
    public override void Configure()
    {
        Delete("policies/{id}");
        Group<WfhGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(DeleteWfhPolicyRequest r, CancellationToken ct)
    {
        var p = await db.WfhPolicies
                        .AuthorizeScope(currentUser, AppPermissions.AttendanceManage)
                        .FirstOrDefaultAsync(p => p.Id == r.Id, ct);

        if (p == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        db.RequireVersion(p, r.IfMatch);
        db.WfhPolicies.Remove(p);

        await db.SaveChangesAsync(ct);
        await Send.NoContentAsync(ct);
    }
}

public class DeleteWfhPolicyRequest : WfhIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}