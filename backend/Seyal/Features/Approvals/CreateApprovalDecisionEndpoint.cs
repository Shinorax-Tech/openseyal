using FluentValidation;
using Seyal.Domain.Services.Approvals;

namespace Seyal.Features.Approvals;

public sealed class ApprovalDecisionValidator : Validator<ApprovalDecisionRequest>
{
    public ApprovalDecisionValidator()
    {
        RuleFor(r => r.ApprovalId).NotEmpty();
        RuleFor(r => r.IfMatch).NotEmpty();
        RuleFor(r => r.Decision).NotNull().IsInEnum();
        RuleFor(r => r.Reason).MaximumLength(2000);
        RuleFor(r => r.Reason).NotEmpty().When(r => r.Decision == ApprovalDecision.Reject);
    }
}

public sealed class CreateApprovalDecisionEndpoint(ApprovalWorkflow workflow, ApprovalDetailQueries details)
    : Endpoint<ApprovalDecisionRequest, ApprovalDetailResponse>
{
    public override void Configure()
    {
        Post("{approvalId:guid}/decisions");
        Group<ApprovalsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(ApprovalDecisionRequest req, CancellationToken ct)
    {
        await workflow.DecideAsync(
            new(req.ApprovalId, req.IfMatch, req.Decision!.Value, req.Reason, req.Terms, false),
            ct);
        var response = await details.ReadAsync(req.ApprovalId, HttpContext, ct);
        await Send.OkAsync(response, ct);
    }
}