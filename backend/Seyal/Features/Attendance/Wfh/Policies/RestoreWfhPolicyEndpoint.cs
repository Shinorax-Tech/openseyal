using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class RestoreWfhPolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreWfhPolicyEndpoint(AppDbContext db,
                                      ICurrentUserService currentUser)
    : Endpoint<RestoreWfhPolicyRequest, WfhPolicyResponse>
{
    public override void Configure()
    {
        Post("policies/{id}/restore");
        Group<WfhGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(RestoreWfhPolicyRequest req, CancellationToken ct)
    {
        var policy = await db.WfhPolicies.AuthorizeScope(
                                 currentUser,
                                 AppPermissions.AttendanceManage).IgnoreQueryFilters(["SoftDelete"])
                             .Include(p => p.Branch)
                             .FirstOrDefaultAsync(p => p.Id == req.Id && p.DeletedAt != null, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (await db.WfhPolicies.AnyAsync(p => p.Id != policy.Id && p.BranchId == policy.BranchId, ct))
            throw new ApiException(409, "Cannot restore because an active WFH policy already exists for this branch.");

        db.RequireVersion(policy, req.IfMatch);

        policy.DeletedAt = null;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw new ApiException(409, "Cannot restore due to a database constraint violation.");
        }

        await Send.OkAsync(WfhPolicyResponse.From(policy), ct);
    }
}