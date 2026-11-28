using Seyal.Domain.Constants;
using Seyal.Domain.Services.Approvals;

namespace Seyal.Features.Approvals;

public sealed class CreateApprovalOverrideEndpoint(ApprovalWorkflow workflow, ApprovalDetailQueries details)
    : Endpoint<ApprovalDecisionRequest, ApprovalDetailResponse>
{
    public override void Configure()
    {
        Post("{approvalId:guid}/overrides");
        Group<ApprovalsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
        PermissionsAll(AppPermissions.ApprovalsOverride);
    }

    public override async Task HandleAsync(ApprovalDecisionRequest req, CancellationToken ct)
    {
        await workflow.DecideAsync(
            new(req.ApprovalId, req.IfMatch, req.Decision!.Value, req.Reason, req.Terms, true),
            ct);
        var response = await details.ReadAsync(req.ApprovalId, HttpContext, ct);
        await Send.OkAsync(response, ct);
    }
}