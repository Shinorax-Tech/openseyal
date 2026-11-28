using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.LeaveManagement.Requests;

public class GetRequestsRequest : GridifyQuery
{
    public bool ActionableOnly { get; set; }
}

public class GetRequestsEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser,
                                 IStorageService storageService)
    : Endpoint<GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>
{
    public override void Configure()
    {
        Get("requests");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetRequestsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.LeaveRequests.AuthorizeAnyScope(
                                 currentUser,
                                 [AppPermissions.LeavesRead, AppPermissions.LeavesApprove],
                                 true,
                                 true,
                                 includeApprovals: true)
                             .AsNoTracking();

        // Access Control Logic: If they don't have global read, limit to direct subordinates

        var cdnPrefix = storageService.PublicCdnPrefix;
        var result = await query
                           .Select(lr => new EmployeeLeaveRequestResponse
                           {
                               DeletedAt = lr.DeletedAt,
                               Id = lr.Id,
                               EmployeeId = lr.EmployeeId,
                               EmployeeCode = lr.Employee.EmployeeCode,
                               EmployeeProfileImageUrl =
                                   lr.Employee.ProfileImage != null
                                       ? cdnPrefix + lr.Employee.ProfileImage.ObjectKey
                                       : null,
                               EmployeeName = lr.Employee.User.FirstName + " " + lr.Employee.User.LastName,
                               DepartmentName = lr.DepartmentName,
                               DepartmentId = lr.DepartmentId,
                               BranchId = lr.BranchId,
                               BranchName = lr.BranchName,
                               StartDate = lr.StartDate,
                               EndDate = lr.EndDate,
                               PartialStartAt = lr.PartialStartAt,
                               PartialEndAt = lr.PartialEndAt,
                               TotalDays = lr.TotalDays,
                               Reason = lr.Reason,
                               Status = lr.Status,
                               RejectedReason = lr.RejectedReason,
                               Type = lr.Type,
                               ProofId = lr.ProofId,
                               ProofFileName = lr.Proof != null ? lr.Proof.Name : null,
                               CreatedAt = lr.CreatedAt,
                               ConcurrencyToken = lr.xmin.ToString()
                           })
                           .WithApprovalCapabilities(currentUser).Actionable(req.ActionableOnly)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, result), ct);
    }
}