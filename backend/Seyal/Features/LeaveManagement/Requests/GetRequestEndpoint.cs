using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.LeaveManagement.Requests;

public class GetRequestRequest
{
    public Guid Id { get; set; }
}

public class GetRequestEndpoint(AppDbContext dbContext,
                                ICurrentUserService currentUser,
                                IStorageService storageService)
    : Endpoint<GetRequestRequest, EmployeeLeaveRequestResponse>
{
    public override void Configure()
    {
        Get("requests/{id}");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetRequestRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var response = await dbContext.LeaveRequests.AuthorizeAnyScope(
                                          currentUser,
                                          [AppPermissions.LeavesRead, AppPermissions.LeavesApprove],
                                          true,
                                          true,
                                          includeApprovals: true)
                                      .AsNoTracking()
                                      .Where(lr => lr.Id == req.Id)
                                      .Select(ApprovalResponseQueries.LeaveProjection(storageService.PublicCdnPrefix))
                                      .WithApprovalCapabilities(currentUser)
                                      .FirstOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}