using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class RestoreLeavePolicyEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RestoreLeavePolicyRequest, LeavePolicyResponse, UpdateLeavePolicyMapper>
{
    public override void Configure()
    {
        Post("{id}/restore");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(RestoreLeavePolicyRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var policy = await dbContext.LeavePolicies.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.LeavesManage)
                                    .IgnoreQueryFilters(["SoftDelete"])
                                    .FirstOrDefaultAsync(
                                        p => p.Id == req.Id &&
                                             p.OrganizationId == organizationId &&
                                             p.DeletedAt != null,
                                        ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var duplicateExists = await dbContext.LeavePolicies
                                             .AnyAsync(
                                                 p => p.Id != req.Id &&
                                                      p.OrganizationId == organizationId &&
                                                      p.BranchId == policy.BranchId &&
                                                      p.Type == policy.Type,
                                                 ct);

        if (duplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore because an active leave policy for this type and branch already exists.");
        }

        dbContext.RequireVersion(policy, req.IfMatch);

        policy.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(policy), ct);
    }
}