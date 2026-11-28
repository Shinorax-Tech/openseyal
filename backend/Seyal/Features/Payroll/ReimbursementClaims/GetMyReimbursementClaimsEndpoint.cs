using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public class GetMyReimbursementClaimsRequest : GridifyQuery { }

public class GetMyReimbursementClaimsEndpoint(AppDbContext dbContext,
                                              ICurrentUserService currentUser,
                                              IStorageService storageService)
    : Endpoint<GetMyReimbursementClaimsRequest, Paging<ReimbursementClaimResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyReimbursementClaimsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var query = dbContext.ReimbursementClaims.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(c => c.OrganizationId == organizationId && c.EmployeeId == employeeId);

        var cdnPrefix = storageService.PublicCdnPrefix;
        var result = await query
                           .Project(dbContext, cdnPrefix)
                           .WithApprovalCapabilities(currentUser).GridifyAsync(req, ct);

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, result), ct);
    }
}