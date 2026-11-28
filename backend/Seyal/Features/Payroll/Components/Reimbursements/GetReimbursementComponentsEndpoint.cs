using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Reimbursements;

public class GetReimbursementComponentsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetReimbursementComponentsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetReimbursementComponentsRequest, Paging<ReimbursementComponentResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<ReimbursementComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetReimbursementComponentsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.ReimbursementComponents.AsNoTracking().Where(c => c.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(ReimbursementComponentResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}