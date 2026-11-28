using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class GetMyTaxDeclarationsRequest : GridifyQuery { }

public class GetMyTaxDeclarationsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyTaxDeclarationsRequest, Paging<TaxDeclarationResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<TaxDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyTaxDeclarationsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var query = dbContext.InvestmentDeclarations.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(d => d.OrganizationId == organizationId && d.EmployeeId == employeeId);

        var result = await query
                           .Select(TaxDeclarationResponse.Projection(false))
                           .GridifyAsync(req, ct);

        await TaxDeclarationResponseNames.PopulateAsync(dbContext, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}