using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class GetTaxDeclarationRequest
{
    public Guid Id { get; set; }
}

public class GetTaxDeclarationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetTaxDeclarationRequest, TaxDeclarationResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<TaxDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetTaxDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var declaration = await dbContext.InvestmentDeclarations.AuthorizeAnyScope(
                                             currentUser,
                                             [AppPermissions.PayrollRead, AppPermissions.TaxDeclarationsApprove],
                                             true)
                                         .AsNoTracking()
                                         .Where(d => d.Id == req.Id && d.OrganizationId == organizationId)
                                         .Select(TaxDeclarationResponse.Projection())
                                         .FirstOrDefaultAsync(ct);

        if (declaration == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var hasReadPermission = HttpContext.User.HasClaim("permissions", AppPermissions.PayrollRead) ||
                                HttpContext.User.HasClaim("permissions", AppPermissions.TaxDeclarationsApprove);
        var isSelf = declaration.EmployeeId == employeeId;

        if (!hasReadPermission && !isSelf)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        await TaxDeclarationResponseNames.PopulateAsync(dbContext, [declaration], ct);
        await Send.OkAsync(declaration, ct);
    }
}