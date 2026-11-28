using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Attendance.Wfh;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class GetApproversPreviewRequest
{
    public ApprovalRequestType RequestType { get; set; }
    public Guid? EmployeeId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateOnly? Date { get; set; }
    public bool IsHalfDay { get; set; }
}

public sealed record ApproversPreviewResponse(bool ApprovalRequired,
                                              bool WillAutoApprove,
                                              IReadOnlyList<ResolvedApprover> Approvers,
                                              IReadOnlyList<string> Errors);

public class GetApproversPreviewEndpoint(AppDbContext db,
                                         ICurrentUserService user,
                                         IApprovalChainResolver resolver,
                                         RequestDayAllocationService allocations)
    : Endpoint<GetApproversPreviewRequest, ApproversPreviewResponse>
{
    public override void Configure()
    {
        Get("approvals/preview");
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetApproversPreviewRequest req, CancellationToken ct)
    {
        if (!Enum.IsDefined(req.RequestType))
            throw new ApiException(400, "Invalid request type.");

        var id = req.EmployeeId ?? user.EmployeeId!.Value;
        var manage = req.RequestType switch
        {
            ApprovalRequestType.Leave => AppPermissions.LeavesManage,
            ApprovalRequestType.Wfh or ApprovalRequestType.AttendanceRegularization => AppPermissions.AttendanceManage,
            ApprovalRequestType.ReimbursementClaim => AppPermissions.ReimbursementsManage,
            _ => AppPermissions.ResignationsManage
        };

        if (id != user.EmployeeId && !await db.Employees.AuthorizeScope(user, manage).AnyAsync(e => e.Id == id, ct))
            throw new ApiException(404, "Employee not found.");

        if (req.RequestType is ApprovalRequestType.AttendanceRegularization or ApprovalRequestType.ReimbursementClaim &&
            !req.Date.HasValue)
            throw new ApiException(400, "Date is required for regularization and reimbursement previews.");

        var required = true;

        if (req.RequestType == ApprovalRequestType.Wfh)
        {
            if (!req.StartDate.HasValue ||
                !req.EndDate.HasValue ||
                req.EndDate < req.StartDate ||
                (req.IsHalfDay && req.StartDate != req.EndDate))
                throw new ApiException(400, "A valid WFH date range is required.");

            var days = await allocations.CalculateAsync(
                           user.OrganizationId!.Value,
                           id,
                           req.StartDate.Value,
                           req.EndDate.Value,
                           req.IsHalfDay,
                           null,
                           ct);
            required = false;

            foreach (var branch in days.Select(d => d.BranchId).Distinct())
            {
                var policy = await WfhRules.PolicyAsync(db, branch, ct);

                if (policy == null || !policy.IsEnabled)
                    throw new ApiException(409, "WFH is unavailable for an effective branch.");

                required |= policy.RequireManagerApproval;
            }
        }

        try
        {
            var chain = required ? await resolver.ResolveAsync(id, req.RequestType, ct, req.Date) : new("{}", []);
            await Send.OkAsync(
                new(required && chain.Approvers.Count > 0, chain.Approvers.Count == 0, chain.Approvers, []),
                ct);
        }
        catch (ApiException ex) when (ex.StatusCode == 409)
        {
            await Send.OkAsync(new(true, false, [], [ex.Message]), ct);
        }
    }
}