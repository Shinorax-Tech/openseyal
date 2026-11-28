using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Earnings;

public class GetEarningComponentsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetEarningComponentsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetEarningComponentsRequest, Paging<EarningComponentResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<EarningComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetEarningComponentsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.EarningComponents.AsNoTracking().Where(c => c.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(EarningComponentResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}