using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

public class RestoreAttendancePolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreAttendancePolicyEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser)
    : Endpoint<RestoreAttendancePolicyRequest, AttendancePolicyResponse, UpdateAttendancePolicyMapper>
{
    public override void Configure()
    {
        Post("attendance-policies/{id}/restore");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(RestoreAttendancePolicyRequest req, CancellationToken ct)
    {
        var policy = await dbContext.AttendancePolicies.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.AttendanceManage)
                                    .IgnoreQueryFilters(["SoftDelete"])
                                    .Include(p => p.Branch)
                                    .FirstOrDefaultAsync(p => p.Id == req.Id && p.DeletedAt != null, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var targetBranchId = policy.BranchId;

        bool duplicateExists;

        if (targetBranchId.HasValue)
        {
            duplicateExists = await dbContext.AttendancePolicies
                                             .AnyAsync(
                                                 p => p.Id != policy.Id && p.BranchId == targetBranchId.Value,
                                                 ct);
        }
        else
        {
            duplicateExists = await dbContext.AttendancePolicies
                                             .AnyAsync(p => p.Id != policy.Id && p.BranchId == null, ct);
        }

        if (duplicateExists)
        {
            var conflictMessage = targetBranchId.HasValue
                                      ? "Cannot restore because another active policy already exists for this branch."
                                      : "Cannot restore because another active default policy already exists.";

            throw new ApiException(409, conflictMessage);
        }

        dbContext.RequireVersion(policy, req.IfMatch);

        policy.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(policy), ct);
    }
}