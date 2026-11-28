using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Reads the effective organization benefit for the requested date and scope.</summary>
public sealed record GetEarnedLeaveBenefitScheduleRequest
{
    [QueryParam]
    public Guid? BranchId { get; init; }

    [QueryParam]
    public DateOnly? AsOf { get; init; }
}

public sealed class GetEarnedLeaveBenefitScheduleEndpoint(AppDbContext db,
                                                          ICurrentUserService currentUser,
                                                          IEmployeeAssignmentService assignments,
                                                          EarnedLeaveBenefitScheduleResolver resolver)
    : Endpoint<GetEarnedLeaveBenefitScheduleRequest, EarnedLeaveBenefitScheduleResponse>
{
    public override void Configure()
    {
        Get("earned-benefit-schedules");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesRead);
    }

    public override async Task HandleAsync(GetEarnedLeaveBenefitScheduleRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.LeavesRead, req.BranchId);

        if (req.BranchId is { } branchId && !await db.Branches.AnyAsync(b => b.Id == branchId, ct))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var organizationId = currentUser.OrganizationId!.Value;
        var date = req.AsOf ?? await assignments.TodayAsync(organizationId, ct);
        var schedule = await resolver.ResolveAsync(organizationId, req.BranchId, date, ct);

        if (schedule == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(EarnedLeaveBenefitScheduleResponse.From(schedule), ct);
    }
}