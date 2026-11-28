using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Posts the incremental entitlement supported by an approved assessment.</summary>
public sealed record GrantStatutoryEarnedLeaveRequest
{
    public Guid EmployeeId { get; init; }
    public Guid? ExpectedCoverageId { get; init; }
    public DateOnly Through { get; init; }
    public string ReviewReference { get; init; } = string.Empty;
    public OshWorkerCategory? OshWorkerCategory { get; init; }
    public StatutoryEarnedLeaveRounding? ApprovedOshRounding { get; init; }
    public DateOnly? ReviewedTamilNaduServiceStart { get; init; }
    public decimal? ReviewedNewSharedDays { get; init; }
    public IReadOnlyList<ReviewedStatutoryShare> ReviewedExistingShares { get; init; } = [];
}

/// <summary>The cumulative entitlement assessed and the incremental credit posted.</summary>
public sealed record GrantStatutoryEarnedLeaveResponse(Guid? LotId,
                                                       Guid CoverageId,
                                                       DateOnly PeriodStart,
                                                       decimal AssessedDays,
                                                       decimal PreviouslyGrantedDays,
                                                       decimal GrantedDays,
                                                       decimal WithheldAtAccumulationLimit = 0m,
                                                       IReadOnlyList<StatutoryAssessmentSource>? Sources = null);

public sealed class GrantStatutoryEarnedLeaveValidator : Validator<GrantStatutoryEarnedLeaveRequest>
{
    public GrantStatutoryEarnedLeaveValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ExpectedCoverageId).Must(id => id != Guid.Empty);
        RuleFor(x => x.Through).Must(date => date.Year is >= 1900 and <= 9998);
        RuleFor(x => x.ReviewReference).NotEmpty().MaximumLength(200);
        RuleFor(x => x.OshWorkerCategory).IsInEnum();
        RuleFor(x => x.ApprovedOshRounding).IsInEnum();
        RuleFor(x => x.ReviewedTamilNaduServiceStart).Must((request, start) =>
            start == null || (start.Value.Year >= 1900 && start <= request.Through));
        RuleFor(x => x.ReviewedNewSharedDays).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.ReviewedExistingShares).Cascade(CascadeMode.Stop).NotNull().Must(shares =>
            shares.Count <= 100 &&
            shares.All(s => s.LotId != Guid.Empty && s.Days > 0m) &&
            shares.Select(s => s.LotId).Distinct().Count() == shares.Count);
    }
}

public sealed class GrantStatutoryEarnedLeaveEndpoint(AppDbContext db,
                                                      ICurrentUserService currentUser,
                                                      IEmployeeAssignmentService assignments,
                                                      EarnedLeaveCoverageResolver coverageResolver,
                                                      StatutoryEarnedLeaveGrantService grantService)
    : Endpoint<GrantStatutoryEarnedLeaveRequest, GrantStatutoryEarnedLeaveResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/grants");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(GrantStatutoryEarnedLeaveRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.LeavesManage, null);

        if (currentUser.UserId is not { } reviewerId)
            throw new ApiException(403, "A reviewer identity is required.");

        var organizationId = currentUser.OrganizationId!.Value;

        if (req.Through >= await assignments.TodayAsync(organizationId, ct))
            throw new ApiException(400, "A statutory assessment requires a completed organization date.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, req.EmployeeId, ct);
        var employee = await db.Employees.AsNoTracking()
                               .SingleOrDefaultAsync(e => e.Id == req.EmployeeId, ct);
        var assignment = await assignments.ResolveAsync(organizationId, req.EmployeeId, req.Through, ct);

        if (employee == null ||
            assignment == null ||
            employee.JoinedAt > req.Through ||
            employee.ExitDate < req.Through)
            throw new ApiException(404, "No employment assignment covers the assessment date.");

        var coverage = await coverageResolver.ResolveEmployeeAsync(assignment, req.Through, ct);

        if (coverage == null || coverage.Regime == EarnedLeaveRegime.OrganizationOnly)
            throw new ApiException(409, "Applicable statutory coverage is required.");

        if (req.ExpectedCoverageId is { } expected && coverage.Id != expected)
        {
            throw new ApiException(
                409,
                "Coverage differs from the reviewed version. Run a new preview before posting.");
        }

        var posting = await grantService.StageAsync(
                          employee,
                          coverage,
                          new(
                              req.Through,
                              req.ReviewReference,
                              req.OshWorkerCategory,
                              req.ApprovedOshRounding,
                              req.ReviewedTamilNaduServiceStart,
                              reviewerId,
                              req.ReviewedNewSharedDays,
                              req.ReviewedExistingShares),
                          ct);
        await StatutoryEarnedLeaveReconciler.ResolveIssuesAsync(
            db,
            employee.Id,
            req.Through,
            coverage.Regime,
            db.Clock.GetUtcNow().UtcDateTime,
            ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var result = new GrantStatutoryEarnedLeaveResponse(
            posting.LotId,
            posting.CoverageId,
            posting.PeriodStart,
            posting.AssessedDays,
            posting.PreviouslyGrantedDays,
            posting.GrantedDays,
            posting.WithheldAtAccumulationLimit,
            posting.Sources);
        await Send.ResponseAsync(result, posting.LotId.HasValue ? 201 : 200, ct);
    }
}