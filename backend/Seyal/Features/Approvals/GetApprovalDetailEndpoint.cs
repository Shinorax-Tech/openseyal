namespace Seyal.Features.Approvals;

public sealed class GetApprovalDetailEndpoint(ApprovalDetailQueries details)
    : Endpoint<ApprovalIdRequest, ApprovalDetailResponse>
{
    public override void Configure()
    {
        Get("{approvalId:guid}");
        Group<ApprovalsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(ApprovalIdRequest req, CancellationToken ct)
    {
        var response = await details.ReadAsync(req.ApprovalId, HttpContext, ct);
        await Send.OkAsync(response, ct);
    }
}