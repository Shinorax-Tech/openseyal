using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class GetSalaryRevisionsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetSalaryRevisionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSalaryRevisionsRequest, Paging<SalaryRevisionResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<SalaryRevisionGroup>();
        Definition.AnyPermission(
            AppPermissions.PayrollManage,
            AppPermissions.PayrollRead,
            AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(GetSalaryRevisionsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.SalaryRevisions.AuthorizeAnyScope(
                                 currentUser,
                                 [
                                     AppPermissions.PayrollManage, AppPermissions.PayrollRead,
                                     AppPermissions.PayrollApprove
                                 ]).AsNoTracking()
                             .Where(r => r.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);
        var intermediateQuery = query.Select(SalaryRevisionResponse.Projection);

        var result = await intermediateQuery.GridifyAsync(req, ct);

        await SalaryRevisionResponseNames.PopulateAsync(dbContext, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}