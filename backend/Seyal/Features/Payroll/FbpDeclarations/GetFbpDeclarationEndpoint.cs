using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class GetFbpDeclarationRequest
{
    public Guid Id { get; set; }
}

public class GetFbpDeclarationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetFbpDeclarationRequest, FbpDeclarationResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<FbpDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetFbpDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var declaration = await dbContext.EmployeeFbpDeclarations.AuthorizeAnyScope(
                                             currentUser,
                                             [AppPermissions.PayrollRead, AppPermissions.PayrollApprove],
                                             true)
                                         .AsNoTracking()
                                         .Where(f => f.Id == req.Id && f.OrganizationId == organizationId)
                                         .Select(FbpDeclarationResponse.Projection)
                                         .FirstOrDefaultAsync(ct);

        if (declaration == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await FbpResponseNames.PopulateAsync(dbContext, [declaration], ct);
        await Send.OkAsync(declaration, ct);
    }
}