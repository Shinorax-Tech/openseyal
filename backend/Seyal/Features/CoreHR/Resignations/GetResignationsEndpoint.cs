using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Resignations;

public class GetResignationsRequest : GridifyQuery
{
    public bool ActionableOnly { get; set; }
}

public class GetResignationsEndpoint(AppDbContext db,
                                     ICurrentUserService user,
                                     IStorageService storageService)
    : Endpoint<GetResignationsRequest, Paging<ResignationResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<ResignationsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetResignationsRequest req, CancellationToken ct)
    {
        var query = db.ResignationRequests.AuthorizeAnyScope(
            user,
            [AppPermissions.ResignationsRead, AppPermissions.ResignationsApprove],
            true,
            true,
            includeApprovals: true);
        await Send.OkAsync(
            await ApprovalResponseQueries.EnrichAsync(
                HttpContext,
                await query.AsNoTracking().Select(ResignationResponse.Projection(storageService.PublicCdnPrefix))
                           .WithApprovalCapabilities(user).Actionable(req.ActionableOnly)
                           .GridifyAsync(req, ct)),
            ct);
    }
}