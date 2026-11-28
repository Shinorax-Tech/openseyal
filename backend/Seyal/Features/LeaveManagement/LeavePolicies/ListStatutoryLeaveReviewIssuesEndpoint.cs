using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class ListStatutoryLeaveReviewIssuesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeResolved { get; set; }
}

public sealed record StatutoryLeaveReviewIssueResponse
{
    public Guid Id { get; init; }
    public Guid EmployeeId { get; init; }
    public Guid BranchId { get; init; }
    public Guid? DepartmentId { get; init; }
    public int AssessmentYear { get; init; }
    public EarnedLeaveRegime? Regime { get; init; }
    public DateOnly Through { get; init; }
    public string Reason { get; init; } = string.Empty;
    public DateTime? ResolvedAt { get; init; }
}

public sealed class ListStatutoryLeaveReviewIssuesEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<ListStatutoryLeaveReviewIssuesRequest, Paging<StatutoryLeaveReviewIssueResponse>>
{
    public override void Configure()
    {
        Get("earned-coverage/review-issues");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(ListStatutoryLeaveReviewIssuesRequest req, CancellationToken ct)
    {
        var query = db.StatutoryLeaveReviewIssues.AsNoTracking().AuthorizeScope(user, AppPermissions.LeavesManage)
                      .Where(i => req.IncludeResolved || i.ResolvedAt == null)
                      .Select(i => new StatutoryLeaveReviewIssueResponse
                      {
                          Id = i.Id,
                          EmployeeId = i.EmployeeId,
                          BranchId = i.BranchId,
                          DepartmentId = i.DepartmentId,
                          AssessmentYear = i.AssessmentYear,
                          Regime = i.Regime,
                          Through = i.Through,
                          Reason = i.Reason,
                          ResolvedAt = i.ResolvedAt
                      });
        await Send.OkAsync(await query.GridifyAsync(req, ct), ct);
    }
}