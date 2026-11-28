using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Finds the selected coverage for an establishment as of a date.</summary>
public sealed record GetEarnedLeaveCoverageRequest
{
    [QueryParam]
    public Guid? BranchId { get; init; }

    [QueryParam]
    public Guid? EmployeeId { get; init; }

    [QueryParam]
    public DateOnly? AsOf { get; init; }
}

public sealed class GetEarnedLeaveCoverageEndpoint(AppDbContext db,
                                                   ICurrentUserService currentUser,
                                                   IEmployeeAssignmentService assignments,
                                                   EarnedLeaveCoverageResolver resolver)
    : Endpoint<GetEarnedLeaveCoverageRequest, EarnedLeaveCoverageResponse>
{
    public override void Configure()
    {
        Get("earned-coverage");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesRead);
    }

    public override async Task HandleAsync(GetEarnedLeaveCoverageRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var date = req.AsOf ?? await assignments.TodayAsync(organizationId, ct);

        if (req.EmployeeId is { } employeeId)
        {
            var assignment = await assignments.ResolveAsync(organizationId, employeeId, date, ct);

            if (assignment == null ||
                (req.BranchId != null && assignment.BranchId != req.BranchId) ||
                !currentUser.CanAccess(AppPermissions.LeavesRead, assignment.BranchId, assignment.DepartmentId))
            {
                await Send.NotFoundAsync(ct);

                return;
            }

            var selected = await resolver.ResolveEmployeeAsync(assignment, date, ct);
            if (selected == null)
                await Send.NotFoundAsync(ct);
            else
                await Send.OkAsync(EarnedLeaveCoverageResponse.From(selected), ct);

            return;
        }

        currentUser.EnsureScope(AppPermissions.LeavesRead, req.BranchId);

        if (req.BranchId is { } branchId && !await db.Branches.AnyAsync(b => b.Id == branchId, ct))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var coverage = await resolver.ResolveAsync(organizationId, req.BranchId, date, ct);

        if (coverage == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(EarnedLeaveCoverageResponse.From(coverage), ct);
    }
}