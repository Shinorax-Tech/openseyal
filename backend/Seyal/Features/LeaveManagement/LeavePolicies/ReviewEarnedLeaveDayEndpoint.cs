using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Records a reviewed OSH day classification with its source evidence.</summary>
public sealed record ReviewEarnedLeaveDayRequest
{
    public Guid EmployeeId { get; init; }
    public DateOnly Date { get; init; }
    public OshEarnedLeaveDayKind Kind { get; init; }
    public string Evidence { get; init; } = string.Empty;

    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }
}

public sealed class ReviewEarnedLeaveDayValidator : Validator<ReviewEarnedLeaveDayRequest>
{
    public ReviewEarnedLeaveDayValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Date).Must(date => date.Year >= 1900);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Evidence).NotEmpty().MaximumLength(500);
    }
}

public sealed class ReviewEarnedLeaveDayEndpoint(AppDbContext db,
                                                 ICurrentUserService currentUser,
                                                 IEmployeeAssignmentService assignments)
    : Endpoint<ReviewEarnedLeaveDayRequest, EarnedLeaveDayResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/day-facts");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(ReviewEarnedLeaveDayRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        if (currentUser.UserId is not { } reviewerId)
            throw new ApiException(403, "A reviewer identity is required.");

        var today = await assignments.TodayAsync(organizationId, ct);

        if (req.Date >= today)
            throw new ApiException(400, "Only completed organization dates can be reviewed.", nameof(req.Date));

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, req.EmployeeId, ct);
        var assignment = await assignments.ResolveAsync(organizationId, req.EmployeeId, req.Date, ct);
        var employedOnDate = await db.Employees.AnyAsync(
                                 e => e.Id == req.EmployeeId &&
                                      e.JoinedAt <= req.Date &&
                                      (e.ExitDate == null || e.ExitDate >= req.Date),
                                 ct);

        if (assignment == null || !employedOnDate)
            throw new ApiException(404, "No employment assignment covers the requested date.");

        currentUser.EnsureScope(AppPermissions.LeavesManage, assignment.BranchId, assignment.DepartmentId);
        var previous = await db.EarnedLeaveDayFacts
                               .Where(f => f.EmployeeId == req.EmployeeId && f.Date == req.Date)
                               .OrderByDescending(f => f.Revision)
                               .FirstOrDefaultAsync(ct);

        if (previous != null)
        {
            currentUser.EnsureScope(AppPermissions.LeavesManage, previous.BranchId, previous.DepartmentId);
            db.RequireVersion(previous, req.IfMatch);
        }
        else if (req.IfMatch != null)
            throw new ApiException(412, "There is no prior fact for the supplied concurrency token.");

        var yearEnd = new DateOnly(req.Date.Year, 12, 31);

        if (await db.StatutoryLeaveCashouts.AnyAsync(
                q => q.EmployeeId == req.EmployeeId &&
                     q.AsOf >= req.Date &&
                     q.AsOf <= yearEnd &&
                     q.Kind == StatutoryLeaveCashoutKind.Separation &&
                     q.State != StatutoryLeaveCashoutState.Released &&
                     (q.SourceRegime ?? q.Coverage.Regime) == EarnedLeaveRegime.OshCode,
                ct))
        {
            throw new ApiException(
                409,
                "This day supports an active OSH separation cashout. Review the cashout before revising its evidence.");
        }

        var fact = new EarnedLeaveDayFact
        {
            OrganizationId = organizationId, EmployeeId = req.EmployeeId, BranchId = assignment.BranchId,
            DepartmentId = assignment.DepartmentId, Date = req.Date, Revision = (previous?.Revision ?? 0) + 1,
            Kind = req.Kind, Evidence = req.Evidence.Trim(), ReviewedByUserId = reviewerId
        };
        db.EarnedLeaveDayFacts.Add(fact);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await Send.CreatedAtAsync<GetEarnedLeaveDayEndpoint>(
            new { employeeId = fact.EmployeeId, date = fact.Date },
            EarnedLeaveDayResponse.From(fact),
            cancellation: ct);
    }
}