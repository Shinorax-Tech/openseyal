using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class ListLeavePoliciesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class ListLeavePoliciesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<ListLeavePoliciesRequest, Paging<LeavePolicyResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<LeavePolicyGroup>();
        PermissionsAll(AppPermissions.LeavesRead);
    }

    public override async Task HandleAsync(ListLeavePoliciesRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.LeavePolicies.AuthorizeScope(
                                 currentUser,
                                 AppPermissions.LeavesRead,
                                 false,
                                 false,
                                 true)
                             .AsNoTracking()
                             .Where(p => p.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var projectedQuery = query.Select(LeavePolicyResponse.Projection);

        var result = await projectedQuery.GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}