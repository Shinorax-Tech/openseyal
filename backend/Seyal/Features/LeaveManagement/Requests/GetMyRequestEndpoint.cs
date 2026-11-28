using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Requests;

public class GetMyRequestRequest
{
    public Guid Id { get; set; }
}

public class GetMyRequestEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyRequestRequest, MyLeaveRequestResponse>
{
    public override void Configure()
    {
        Get("requests/me/{id}");
        Group<LeaveGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyRequestRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var leaveRequest = await dbContext.LeaveRequests.AuthorizeScope(
                                              currentUser,
                                              "",
                                              true)
                                          .AsNoTracking()
                                          .Where(lr => lr.Id == req.Id && lr.EmployeeId == currentUser.EmployeeId)
                                          .Select(ApprovalResponseQueries.MyLeaveProjection())
                                          .FirstOrDefaultAsync(ct);

        if (leaveRequest == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, leaveRequest), ct);
    }
}