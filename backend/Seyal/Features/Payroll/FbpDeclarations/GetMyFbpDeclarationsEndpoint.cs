using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class GetMyFbpDeclarationsRequest : GridifyQuery { }

public class GetMyFbpDeclarationsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyFbpDeclarationsRequest, Paging<FbpDeclarationResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<FbpDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyFbpDeclarationsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var intermediateQuery = dbContext.EmployeeFbpDeclarations.AuthorizeScope(
                                             currentUser,
                                             "",
                                             true)
                                         .AsNoTracking()
                                         .Where(f => f.OrganizationId == organizationId && f.EmployeeId == employeeId)
                                         .Select(FbpDeclarationResponse.Projection);

        var result = await intermediateQuery.GridifyAsync(req, ct);

        await FbpResponseNames.PopulateAsync(dbContext, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}