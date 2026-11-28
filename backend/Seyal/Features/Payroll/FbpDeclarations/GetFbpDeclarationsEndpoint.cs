using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class GetFbpDeclarationsRequest : GridifyQuery { }

public class GetFbpDeclarationsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetFbpDeclarationsRequest, Paging<FbpDeclarationResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<FbpDeclarationGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(GetFbpDeclarationsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var intermediateQuery = dbContext.EmployeeFbpDeclarations.AuthorizeAnyScope(
                                             currentUser,
                                             [AppPermissions.PayrollRead, AppPermissions.PayrollApprove])
                                         .AsNoTracking()
                                         .Where(f => f.OrganizationId == organizationId)
                                         .Select(FbpDeclarationResponse.Projection);

        var result = await intermediateQuery.GridifyAsync(req, ct);

        await FbpResponseNames.PopulateAsync(dbContext, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}