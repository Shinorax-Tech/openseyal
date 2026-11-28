using FluentValidation;
using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public sealed class GetApprovalInboxRequest : GridifyQuery
{
    public ApprovalInboxView View { get; set; } = ApprovalInboxView.Assigned;
}

public sealed class GetApprovalInboxValidator : Validator<GetApprovalInboxRequest>
{
    public GetApprovalInboxValidator()
    {
        RuleFor(r => r.View).IsInEnum();
    }
}

public sealed class GetApprovalInboxEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetApprovalInboxRequest, Paging<ApprovalInboxItem>>
{
    public override void Configure()
    {
        Get("");
        Group<ApprovalsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetApprovalInboxRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.OrderBy))
        {
            req.OrderBy = req.View == ApprovalInboxView.Reviewed
                              ? "CreatedAt desc,ApprovalId desc"
                              : "CreatedAt,ApprovalId";
        }
        var page = await ApprovalInboxQueries.Visible(db, user, true, req.View).GridifyAsync(req, ct);
        await Send.OkAsync(page, ct);
    }
}