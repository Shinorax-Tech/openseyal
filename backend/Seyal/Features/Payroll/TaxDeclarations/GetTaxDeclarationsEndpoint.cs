using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class GetTaxDeclarationsRequest : GridifyQuery { }

public class GetTaxDeclarationsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetTaxDeclarationsRequest, Paging<TaxDeclarationResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<TaxDeclarationGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.TaxDeclarationsApprove);
    }

    public override async Task HandleAsync(GetTaxDeclarationsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.InvestmentDeclarations.AuthorizeAnyScope(
                                 currentUser,
                                 [AppPermissions.PayrollRead, AppPermissions.TaxDeclarationsApprove])
                             .AsNoTracking()
                             .Where(d => d.OrganizationId == organizationId);

        var result = await query
                           .Select(TaxDeclarationResponse.Projection(false))
                           .GridifyAsync(req, ct);

        await TaxDeclarationResponseNames.PopulateAsync(dbContext, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}