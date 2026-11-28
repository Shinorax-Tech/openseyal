using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class DeleteLeavePolicyEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteLeavePolicyRequest, object>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(DeleteLeavePolicyRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var policy = await dbContext.LeavePolicies.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.LeavesManage)
                                    .FirstOrDefaultAsync(p => p.Id == req.Id && p.OrganizationId == organizationId, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(policy, req.IfMatch);

        dbContext.LeavePolicies.Remove(policy);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}