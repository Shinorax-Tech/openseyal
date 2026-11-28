using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

public class GetBenefitComponentsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetBenefitComponentsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetBenefitComponentsRequest, Paging<BenefitComponentResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<BenefitComponentGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetBenefitComponentsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.BenefitComponents.AsNoTracking().Where(c => c.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(BenefitComponentResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}