using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class GetLeavePolicyEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetLeavePolicyRequest, LeavePolicyResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<LeavePolicyGroup>();
        PermissionsAll(AppPermissions.LeavesRead);
    }

    public override async Task HandleAsync(GetLeavePolicyRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.LeavePolicies.AuthorizeScope(
                                 currentUser,
                                 AppPermissions.LeavesRead,
                                 false,
                                 false,
                                 true)
                             .AsNoTracking();
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var policy = await query.Where(p => p.Id == req.Id && p.OrganizationId == organizationId)
                                .Select(LeavePolicyResponse.Projection)
                                .FirstOrDefaultAsync(ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(policy, ct);
    }
}