using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public class GetReimbursementClaimsRequest : GridifyQuery
{
    public bool ActionableOnly { get; set; }
}

public class GetReimbursementClaimsEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser,
                                            IStorageService storageService)
    : Endpoint<GetReimbursementClaimsRequest, Paging<ReimbursementClaimResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetReimbursementClaimsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.ReimbursementClaims.AuthorizeAnyScope(
                                 currentUser,
                                 [AppPermissions.ReimbursementsRead, AppPermissions.ReimbursementsApprove],
                                 true,
                                 true,
                                 includeApprovals: true)
                             .AsNoTracking()
                             .Where(c => c.OrganizationId == organizationId);

        var cdnPrefix = storageService.PublicCdnPrefix;
        var result = await query
                           .Project(dbContext, cdnPrefix)
                           .WithApprovalCapabilities(currentUser).Actionable(req.ActionableOnly)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, result), ct);
    }
}