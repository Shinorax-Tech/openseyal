using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Deductions;

public class GetDeductionComponentsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetDeductionComponentsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetDeductionComponentsRequest, Paging<DeductionComponentResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<DeductionComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetDeductionComponentsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.DeductionComponents.AsNoTracking().Where(c => c.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(DeductionComponentResponse.Projection)
                           .GridifyAsync(req, ct);
        await Send.OkAsync(result, ct);
    }
}