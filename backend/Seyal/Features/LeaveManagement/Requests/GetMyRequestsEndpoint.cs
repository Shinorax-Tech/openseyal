using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Requests;

public class GetMyRequestsRequest : GridifyQuery { }

public class GetMyRequestsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyRequestsRequest, Paging<MyLeaveRequestResponse>>
{
    public override void Configure()
    {
        Get("requests/me");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetMyRequestsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.LeaveRequests.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(lr => lr.EmployeeId == currentUser.EmployeeId);

        var result = await query
                           .Select(ApprovalResponseQueries.MyLeaveProjection())
                           .WithApprovalCapabilities(currentUser).GridifyAsync(req, ct);

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, result), ct);
    }
}