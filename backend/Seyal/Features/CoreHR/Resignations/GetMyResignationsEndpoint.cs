using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Resignations;

public class GetMyResignationsRequest : GridifyQuery { }

public class GetMyResignationsEndpoint(AppDbContext db,
                                       ICurrentUserService user,
                                       IStorageService storageService)
    : Endpoint<GetMyResignationsRequest, Paging<ResignationResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<ResignationsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyResignationsRequest req, CancellationToken ct)
    {
        var query = db.ResignationRequests.Where(r => r.EmployeeId == user.EmployeeId);
        await Send.OkAsync(
            await ApprovalResponseQueries.EnrichAsync(
                HttpContext,
                await query.AsNoTracking().Select(ResignationResponse.Projection(storageService.PublicCdnPrefix))
                           .WithApprovalCapabilities(user).GridifyAsync(req, ct)),
            ct);
    }
}