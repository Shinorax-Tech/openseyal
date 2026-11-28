using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Approves a statutory payout using documented statutory wage and tax evidence.</summary>
public sealed record ApproveStatutoryLeaveCashoutRequest
{
    public Guid EmployeeId { get; init; }
    public DateOnly AsOf { get; init; }
    public StatutoryLeaveCashoutKind Kind { get; init; }
    public EarnedLeaveRegime? SourceRegime { get; init; }
    public decimal Days { get; init; }
    public decimal DailyWage { get; init; }
    public decimal TaxableAmount { get; init; }
    public string WageEvidence { get; init; } = string.Empty;
    public string ReviewReference { get; init; } = string.Empty;
    public Guid? RefusedRequestId { get; init; }
    public OshWorkerCategory? ReviewedOshWorkerCategory { get; init; }
    public StatutoryEarnedLeaveRounding? ApprovedOshRounding { get; init; }
}

/// <summary>A frozen statutory leave payment and its payroll attachment state.</summary>
public sealed record StatutoryLeaveCashoutResponse(Guid Id,
                                                   Guid EmployeeId,
                                                   DateOnly AsOf,
                                                   StatutoryLeaveCashoutKind Kind,
                                                   StatutoryLeaveCashoutState State,
                                                   decimal Days,
                                                   decimal UnpostedSeparationDays,
                                                   decimal DailyWage,
                                                   decimal PayoutAmount,
                                                   decimal TaxableAmount,
                                                   Guid? PaySlipId,
                                                   string ConcurrencyToken,
                                                   EarnedLeaveRegime? SourceRegime)
{
    internal static StatutoryLeaveCashoutResponse From(StatutoryLeaveCashout quote)
        => new(
            quote.Id,
            quote.EmployeeId,
            quote.AsOf,
            quote.Kind,
            quote.State,
            quote.Days,
            quote.UnpostedSeparationDays,
            quote.DailyWage,
            quote.PayoutAmount,
            quote.TaxableAmount,
            quote.PaySlipId,
            quote.xmin.ToString(),
            quote.SourceRegime);
}

public sealed class ApproveStatutoryLeaveCashoutValidator : Validator<ApproveStatutoryLeaveCashoutRequest>
{
    public ApproveStatutoryLeaveCashoutValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.AsOf).Must(date => date.Year is >= 1900 and <= 9998);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.SourceRegime)
            .Must(r => r is null or EarnedLeaveRegime.OshCode or EarnedLeaveRegime.TamilNaduShops);
        RuleFor(x => x.Days).GreaterThanOrEqualTo(0m).PrecisionScale(18, 2, true);
        RuleFor(x => x.Days).GreaterThan(0m).When(x => x.Kind != StatutoryLeaveCashoutKind.Separation);
        RuleFor(x => x.DailyWage).GreaterThanOrEqualTo(0m).PrecisionScale(18, 2, true);
        RuleFor(x => x.DailyWage).GreaterThan(0m).When(x => x.Days > 0m);
        RuleFor(x => x.TaxableAmount).GreaterThanOrEqualTo(0m).PrecisionScale(18, 2, true);
        RuleFor(x => x.WageEvidence).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ReviewReference).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ReviewedOshWorkerCategory).IsInEnum();
        RuleFor(x => x.ApprovedOshRounding).IsInEnum();
    }
}

public sealed class ApproveStatutoryLeaveCashoutEndpoint(AppDbContext db,
                                                         IEmployeeAssignmentService assignments,
                                                         EarnedLeaveCoverageResolver coverageResolver,
                                                         ICurrentUserService user)
    : Endpoint<ApproveStatutoryLeaveCashoutRequest, StatutoryLeaveCashoutResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/cashouts");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Description(b => b.ClearDefaultProduces(200).Produces<StatutoryLeaveCashoutResponse>(201));
    }

    public override async Task HandleAsync(ApproveStatutoryLeaveCashoutRequest req, CancellationToken ct)
    {
        var organizationId = user.OrganizationId!.Value;

        if (user.UserId is not { } reviewer)
            throw new ApiException(403, "A reviewer identity is required.");
        if (req.AsOf >= await assignments.TodayAsync(organizationId, ct))
            throw new ApiException(400, "Approve payments for completed organization dates.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, req.EmployeeId, ct);
        var employee = await db.Employees.AsNoTracking()
                               .SingleOrDefaultAsync(e => e.Id == req.EmployeeId, ct);
        var assignment = await assignments.ResolveAsync(organizationId, req.EmployeeId, req.AsOf, ct);

        if (employee == null || assignment == null || employee.JoinedAt > req.AsOf || employee.ExitDate < req.AsOf)
            throw new ApiException(404, "No employment assignment covers the assessment date.");

        user.EnsureScope(AppPermissions.LeavesManage, assignment.BranchId, assignment.DepartmentId);
        user.EnsureScope(AppPermissions.PayrollRun, assignment.BranchId, assignment.DepartmentId);
        var currentCoverage = await coverageResolver.ResolveEmployeeAsync(assignment, req.AsOf, ct);
        var source = req.SourceRegime ?? currentCoverage?.Regime;

        if (source is not (EarnedLeaveRegime.OshCode or EarnedLeaveRegime.TamilNaduShops))
            throw new ApiException(409, "Select the statutory source regime for the payment.");

        var currentlyCovered = currentCoverage != null &&
                               (currentCoverage.Regime == source ||
                                currentCoverage.Regime == EarnedLeaveRegime.Combined);
        var coverage = currentCoverage;

        if (!currentlyCovered)
        {
            if (req.Kind != StatutoryLeaveCashoutKind.Separation)
                throw new ApiException(409, "The quote source must match the approved year-end profile.");

            user.EnsureScope(AppPermissions.LeavesManage, null);
            coverage = await db.StatutoryLeaveLots.AsNoTracking()
                               .Where(l => l.EmployeeId == employee.Id &&
                                           l.AvailableFrom <= req.AsOf &&
                                           (l.SourceRegime ?? l.Coverage.Regime) ==
                                           source &&
                                           (l.RemainingDays > 0m || l.PayableDays > 0m))
                               .OrderByDescending(l => l.AssessmentThrough)
                               .Select(l => l.Coverage)
                               .FirstOrDefaultAsync(ct);
        }

        if (coverage == null || (coverage.Regime == EarnedLeaveRegime.Combined && coverage.CombinedTreatment == null))
            throw new ApiException(409, "Resolved statutory coverage is required to approve this payment.");

        if (req.Kind == StatutoryLeaveCashoutKind.Separation &&
            await db.StatutoryLeaveCashouts.AnyAsync(
                c => c.EmployeeId == req.EmployeeId &&
                     c.AsOf == req.AsOf &&
                     c.Kind == req.Kind &&
                     (c.SourceRegime ?? c.Coverage.Regime) == source &&
                     c.State != StatutoryLeaveCashoutState.Released,
                ct))
            throw new ApiException(409, "An active cashout already exists for this assessment.");

        var unposted = 0m;
        var tamilNaduNonpayable = false;

        if (req.Kind == StatutoryLeaveCashoutKind.Separation)
        {
            if (employee.ExitDate != req.AsOf)
                throw new ApiException(409, "Separation encashment must use the recorded exit date.");

            var separation = await db.EmployeeSeparations.AsNoTracking()
                                     .SingleOrDefaultAsync(
                                         s => s.EmployeeId == employee.Id &&
                                              s.LastWorkingDay == req.AsOf,
                                         ct);

            if (separation == null)
                throw new ApiException(409, "The separation must be recorded before assessing statutory payment.");

            if (source == EarnedLeaveRegime.TamilNaduShops)
            {
                tamilNaduNonpayable = separation.SeparationType != SeparationType.Termination &&
                                      (separation.SeparationType != SeparationType.Resignation ||
                                       !await db.LeaveRequests.AnyAsync(
                                            r => r.Id == req.RefusedRequestId &&
                                                 r.EmployeeId == employee.Id &&
                                                 r.Type == LeaveType.Earned &&
                                                 r.Status == RequestStatus.Rejected,
                                            ct));

                if (tamilNaduNonpayable && req.Days > 0m)
                    throw new ApiException(409, "Review the Tamil Nadu separation and qualifying refusal conditions.");
            }
            else
            {
                if (separation.SeparationType is not (SeparationType.Termination or
                                                      SeparationType.Resignation or
                                                      SeparationType.Retirement or
                                                      SeparationType.Deceased))
                    throw new ApiException(409, "Review whether the recorded separation is a qualifying OSH event.");

                if (currentlyCovered)
                    unposted = await ReadUnpostedOshDaysAsync(req, employee, coverage, ct);
            }
        }
        else if (source != EarnedLeaveRegime.OshCode || req.AsOf.Month != 12 || req.AsOf.Day != 31)
            throw new ApiException(400, "Year-end cashouts require OSH coverage and a December 31 assessment date.");

        const decimal firstUnsupportedPayout = 9_999_999_999_999_999.995m;

        if (req.DailyWage > 0m && req.Days >= firstUnsupportedPayout / req.DailyWage)
            throw new ApiException(400, "The assessed payout exceeds the supported amount.", nameof(req.DailyWage));

        var payout = Math.Round(req.Days * req.DailyWage, 2, MidpointRounding.AwayFromZero);

        if (req.TaxableAmount > payout)
            throw new ApiException(400, "Taxable amount cannot exceed the assessed payout.", nameof(req.TaxableAmount));

        var quote = new StatutoryLeaveCashout
        {
            OrganizationId = organizationId, EmployeeId = employee.Id, BranchId = assignment.BranchId,
            DepartmentId = assignment.DepartmentId, Coverage = coverage, SourceRegime = source,
            ApprovedByUserId = reviewer,
            Kind = req.Kind, State = StatutoryLeaveCashoutState.Approved, AsOf = req.AsOf,
            Days = req.Days, DailyWage = req.DailyWage, PayoutAmount = payout, TaxableAmount = req.TaxableAmount,
            WageEvidence = req.WageEvidence.Trim(), ReviewReference = req.ReviewReference.Trim()
        };

        // ResolveAsync returns a no-tracking coverage row.
        db.Attach(coverage);
        if (!tamilNaduNonpayable)
            await StatutoryLeaveCashoutAccounting.ReserveAsync(db, quote, unposted, ct);
        db.StatutoryLeaveCashouts.Add(quote);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await Send.CreatedAtAsync<GetStatutoryLeaveCashoutEndpoint>(
            new { id = quote.Id },
            StatutoryLeaveCashoutResponse.From(quote),
            cancellation: ct);
    }

    private async Task<decimal> ReadUnpostedOshDaysAsync(ApproveStatutoryLeaveCashoutRequest req,
                                                         Employee employee,
                                                         EarnedLeaveCoverage coverage,
                                                         CancellationToken ct)
    {
        if ((coverage.OshWorkerCategory ?? req.ReviewedOshWorkerCategory) is not { } worker ||
            (coverage.ApprovedOshRounding ?? req.ApprovedOshRounding) is not { } rounding)
            throw new ApiException(400, "An approved worker category and rounding treatment are required.");
        if ((req.ReviewedOshWorkerCategory.HasValue && req.ReviewedOshWorkerCategory != worker) ||
            (req.ApprovedOshRounding.HasValue && req.ApprovedOshRounding != rounding))
            throw new ApiException(409, "The payment inputs conflict with the published OSH profile.");

        var year = new DateOnly(req.AsOf.Year, 1, 1);
        var from = employee.JoinedAt > year ? employee.JoinedAt : year;
        var facts = await db.EarnedLeaveDayFacts.Where(f => f.EmployeeId == employee.Id &&
                                                            f.Date >= from &&
                                                            f.Date <= req.AsOf)
                            .GroupBy(f => f.Date).Select(g => g.OrderByDescending(f => f.Revision).First())
                            .AsNoTracking().ToListAsync(ct);

        if (facts.Count != req.AsOf.DayNumber - from.DayNumber + 1)
            throw new ApiException(409, "Review all OSH days through exit before approving this payment.");

        var result = StatutoryEarnedLeaveCalculator.EvaluateOsh(
            employee.JoinedAt,
            req.AsOf,
            facts.Count(f => f.Kind == OshEarnedLeaveDayKind.Worked),
            0,
            worker,
            true);
        var gross = rounding switch
        {
            StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals =>
                Math.Round(result.UnroundedSeparationDays, 2, MidpointRounding.AwayFromZero),
            StatutoryEarnedLeaveRounding.WholeDaysRoundDown => Math.Floor(result.UnroundedSeparationDays),
            StatutoryEarnedLeaveRounding.WholeDaysRoundUp => Math.Ceiling(result.UnroundedSeparationDays),
            _ => throw new ArgumentOutOfRangeException(nameof(req))
        };
        var posted = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == employee.Id &&
                                                            l.PeriodStart == year &&
                                                            (l.SourceRegime ?? l.Coverage.Regime) ==
                                                            EarnedLeaveRegime.OshCode)
                             .SumAsync(l => l.GrantedDays - l.Corrections.Sum(c => c.Days), ct);

        if (posted > gross)
            throw new ApiException(409, "Review the reduction in accrued OSH days before approving this payment.");

        return gross - posted;
    }
}