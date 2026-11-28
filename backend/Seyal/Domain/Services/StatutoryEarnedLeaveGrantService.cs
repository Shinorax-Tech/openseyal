using System.Text.Json;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Domain.Services;

public sealed record ApprovedStatutoryAssessment(DateOnly Through,
                                                 string ReviewReference,
                                                 OshWorkerCategory? OshWorkerCategory = null,
                                                 StatutoryEarnedLeaveRounding? ApprovedOshRounding = null,
                                                 DateOnly? ReviewedTamilNaduServiceStart = null,
                                                 Guid? ReviewedByUserId = null,
                                                 decimal? ReviewedNewSharedDays = null,
                                                 IReadOnlyList<ReviewedStatutoryShare>? ReviewedExistingShares = null);

public sealed record ReviewedStatutoryShare(Guid LotId, decimal Days);

public sealed record StatutoryAssessmentPosting(Guid? LotId,
                                                Guid CoverageId,
                                                DateOnly PeriodStart,
                                                decimal AssessedDays,
                                                decimal PreviouslyGrantedDays,
                                                decimal GrantedDays,
                                                decimal WithheldAtAccumulationLimit,
                                                IReadOnlyList<StatutoryAssessmentSource>? Sources = null);

public sealed record StatutoryAssessmentSource(EarnedLeaveRegime Regime,
                                               DateOnly PeriodStart,
                                               decimal AssessedDays,
                                               decimal PreviouslyCreditedDays);

public sealed partial class StatutoryEarnedLeaveGrantService(AppDbContext db)
{
    // A caller holds the employee lock and saves the result in the same transaction.
    public async Task<StatutoryAssessmentPosting> StageAsync(Employee employee,
                                                             EarnedLeaveCoverage coverage,
                                                             ApprovedStatutoryAssessment req,
                                                             CancellationToken ct)
    {
        if (coverage.Regime == EarnedLeaveRegime.Combined)
        {
            if (coverage.CombinedTreatment == CombinedEarnedLeaveTreatment.ReviewedSharedCredits)
                return await StageReviewedSharedAsync(employee, coverage, req, ct);

            if (coverage.CombinedTreatment != CombinedEarnedLeaveTreatment.IndependentGrants)
                throw new ApiException(409, "An approved treatment for the overlapping statutory rights is required.");
            if (req.ReviewedNewSharedDays.HasValue || req.ReviewedExistingShares is { Count: > 0 })
                throw new ApiException(400, "This profile publishes independent grants.");

            var osh = await StageSingleAsync(
                          employee,
                          coverage,
                          EarnedLeaveRegime.OshCode,
                          req with { ReviewedTamilNaduServiceStart = null },
                          ct);
            var tamilNadu = await StageSingleAsync(
                                employee,
                                coverage,
                                EarnedLeaveRegime.TamilNaduShops,
                                req with { OshWorkerCategory = null, ApprovedOshRounding = null },
                                ct);

            return new(
                osh.LotId ?? tamilNadu.LotId,
                coverage.Id,
                osh.PeriodStart,
                osh.AssessedDays + tamilNadu.AssessedDays,
                osh.PreviouslyGrantedDays + tamilNadu.PreviouslyGrantedDays,
                osh.GrantedDays + tamilNadu.GrantedDays,
                tamilNadu.WithheldAtAccumulationLimit,
                [
                    new(EarnedLeaveRegime.OshCode, osh.PeriodStart, osh.AssessedDays, osh.PreviouslyGrantedDays),
                    new(
                        EarnedLeaveRegime.TamilNaduShops,
                        tamilNadu.PeriodStart,
                        tamilNadu.AssessedDays,
                        tamilNadu.PreviouslyGrantedDays)
                ]);
        }

        if (coverage.Regime is not (EarnedLeaveRegime.OshCode or EarnedLeaveRegime.TamilNaduShops))
            throw new ApiException(409, "A reconciled statutory regime is required before posting.");

        if (req.ReviewedNewSharedDays.HasValue || req.ReviewedExistingShares is { Count: > 0 })
            throw new ApiException(400, "Shared credits require approved combined coverage.");

        return await StageSingleAsync(employee, coverage, coverage.Regime, req, ct);
    }

    private async Task<StatutoryAssessmentPosting> StageSingleAsync(Employee employee,
                                                                    EarnedLeaveCoverage coverage,
                                                                    EarnedLeaveRegime source,
                                                                    ApprovedStatutoryAssessment req,
                                                                    CancellationToken ct)
    {
        var assessment = source == EarnedLeaveRegime.OshCode
                             ? await AssessOshAsync(req, employee, coverage, ct)
                             : AssessTamilNadu(req, employee, coverage);
        var previous = await ReadPreviousAsync(employee.Id, source, assessment.Period, ct);
        var credited = previous.Credited;
        var accounted = credited + previous.Withheld;

        if (previous.Latest > req.Through)
            throw new ApiException(409, "A more recent assessment already exists for the same period.");

        if (accounted > assessment.Days)
        {
            throw new ApiException(
                409,
                "The assessment would reduce already granted statutory days. Review the correction.");
        }

        var change = assessment.Days - accounted;

        if (change == 0m)
            return new(null, coverage.Id, assessment.Period, assessment.Days, credited, 0m, 0m);

        await EnsureNoSeparationQuoteAsync(employee.Id, req.Through, [source], ct);
        var posted = change;

        if (source == EarnedLeaveRegime.TamilNaduShops)
        {
            var remaining = await ReadTamilNaduBalanceAsync(employee.Id, ct);
            posted = Math.Min(change, Math.Max(0m, 45m - remaining));
        }

        var balance = await LoadBalanceAsync(employee, ct);
        var lot = StageCredit(
            employee,
            coverage,
            req,
            source,
            assessment.Period,
            assessment.Trace,
            posted,
            change - posted,
            balance);

        return new(lot.Id, coverage.Id, assessment.Period, assessment.Days, credited, posted, change - posted);
    }

    private async Task<(DateOnly Period, decimal Days, string Trace)> AssessOshAsync(ApprovedStatutoryAssessment req,
        Employee employee,
        EarnedLeaveCoverage coverage,
        CancellationToken ct)
    {
        if ((coverage.OshWorkerCategory ?? req.OshWorkerCategory) is not { } worker ||
            (coverage.ApprovedOshRounding ?? req.ApprovedOshRounding) is not { } rounding ||
            req.ReviewedTamilNaduServiceStart != null)
            throw new ApiException(400, "A reviewed OSH worker category and rounding treatment are required.");
        if ((req.OshWorkerCategory.HasValue && req.OshWorkerCategory != worker) ||
            (req.ApprovedOshRounding.HasValue && req.ApprovedOshRounding != rounding))
            throw new ApiException(409, "The assessment inputs conflict with the published OSH profile.");

        var first = new DateOnly(req.Through.Year, 1, 1);
        var from = employee.JoinedAt > first ? employee.JoinedAt : first;
        var facts = await db.EarnedLeaveDayFacts.AsNoTracking()
                            .Where(f => f.EmployeeId == employee.Id && f.Date >= from && f.Date <= req.Through)
                            .GroupBy(f => f.Date).Select(g => g.OrderByDescending(f => f.Revision).First())
                            .ToListAsync(ct);

        if (facts.Count != req.Through.DayNumber - from.DayNumber + 1)
            throw new ApiException(409, "Review all statutory day facts through the assessment date before posting.");

        var worked = facts.Count(f => f.Kind == OshEarnedLeaveDayKind.Worked);
        var eligibilityOnly = facts.Count(f => f.Kind is OshEarnedLeaveDayKind.Layoff or
                                                         OshEarnedLeaveDayKind.MaternityLeave or
                                                         OshEarnedLeaveDayKind.AnnualLeave);
        var result = StatutoryEarnedLeaveCalculator.EvaluateOsh(
            employee.JoinedAt,
            req.Through,
            worked,
            eligibilityOnly,
            worker,
            false);
        var days = rounding switch
        {
            StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals =>
                Math.Round(result.UnroundedUsableDays, 2, MidpointRounding.AwayFromZero),
            StatutoryEarnedLeaveRounding.WholeDaysRoundDown => Math.Floor(result.UnroundedUsableDays),
            StatutoryEarnedLeaveRounding.WholeDaysRoundUp => Math.Ceiling(result.UnroundedUsableDays),
            _ => throw new ArgumentOutOfRangeException(nameof(req))
        };

        return (first, days, JsonSerializer.Serialize(
                    new
                    {
                        Result = result, Rounding = rounding, Worker = worker,
                        FactIds = facts.OrderBy(f => f.Date).Select(f => f.Id)
                    }));
    }

    private static (DateOnly Period, decimal Days, string Trace) AssessTamilNadu(ApprovedStatutoryAssessment req,
        Employee employee,
        EarnedLeaveCoverage coverage)
    {
        if ((coverage.ReviewedTamilNaduServiceStart ?? req.ReviewedTamilNaduServiceStart) is not { } start ||
            start < employee.JoinedAt ||
            req.OshWorkerCategory != null ||
            req.ApprovedOshRounding != null)
            throw new ApiException(400, "The reviewed continuous service start date is required.");
        if (req.ReviewedTamilNaduServiceStart.HasValue && req.ReviewedTamilNaduServiceStart != start)
            throw new ApiException(409, "The assessment conflicts with the published service review.");

        var result = StatutoryEarnedLeaveCalculator.EvaluateTamilNadu(start, req.Through, []);

        return (result.CurrentServicePeriodStart ?? start, result.PeriodGrantDays, JsonSerializer.Serialize(result));
    }
}