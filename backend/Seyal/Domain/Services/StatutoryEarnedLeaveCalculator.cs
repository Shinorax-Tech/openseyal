using Seyal.Domain.Entities.Leave;

namespace Seyal.Domain.Services;

public enum TamilNaduServiceInterruptionKind
{
    SicknessAccidentOrAuthorisedLeave,
    Lockout,
    LawfulStrike,
    InvoluntaryUnemployment,
    Other
}

public sealed record TamilNaduServiceInterruption(DateOnly Date, TamilNaduServiceInterruptionKind Kind);

public sealed record TamilNaduInterruptedPeriod(DateOnly ServicePeriodStart,
                                                int AuthorisedAbsenceDays,
                                                int InvoluntaryUnemploymentDays,
                                                int OtherInterruptionDays);

public sealed record OshEarnedLeaveResult(int ThresholdDays,
                                          int EligibilityDays,
                                          int WorkedDays,
                                          int DaysCountedTowardThreshold,
                                          int RateDivisor,
                                          bool Eligible,
                                          decimal UnroundedEarnedDays,
                                          decimal UnroundedUsableDays,
                                          decimal UnroundedSeparationDays);

public sealed record TamilNaduEarnedLeaveResult(DateOnly FirstAnniversary,
                                                DateOnly? CurrentServicePeriodStart,
                                                DateOnly? CurrentServicePeriodEndExclusive,
                                                decimal PeriodGrantDays,
                                                decimal AccumulationLimitDays,
                                                IReadOnlyList<TamilNaduInterruptedPeriod> PeriodsRequiringReview);

public static class StatutoryEarnedLeaveCalculator
{
    public static OshEarnedLeaveResult EvaluateOsh(DateOnly joinedAt,
                                                   DateOnly through,
                                                   int workedDays,
                                                   int eligibilityOnlyDays,
                                                   OshWorkerCategory category,
                                                   bool qualifyingSeparation)
    {
        if (joinedAt > through)
            throw new ArgumentOutOfRangeException(nameof(joinedAt));

        var yearStart = new DateOnly(through.Year, 1, 1);
        var periodStart = joinedAt > yearStart ? joinedAt : yearStart;
        var observedDays = through.DayNumber - periodStart.DayNumber + 1;

        if (workedDays < 0 || workedDays > observedDays)
            throw new ArgumentOutOfRangeException(nameof(workedDays));
        if (eligibilityOnlyDays < 0 || eligibilityOnlyDays > observedDays - workedDays)
            throw new ArgumentOutOfRangeException(nameof(eligibilityOnlyDays));

        var eligibilityDays = workedDays + eligibilityOnlyDays;
        var threshold = 180;
        var daysCountedTowardThreshold = eligibilityDays;

        if (periodStart > yearStart && eligibilityDays < threshold)
        {
            var remaining = new DateOnly(through.Year, 12, 31).DayNumber - periodStart.DayNumber + 1;
            threshold = (remaining + 3) / 4;
            daysCountedTowardThreshold = workedDays;
        }

        var divisor = category switch
        {
            OshWorkerCategory.Standard => 20,
            OshWorkerCategory.Adolescent or OshWorkerCategory.BelowGroundMine => 15,
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        };

        var eligible = daysCountedTowardThreshold >= threshold;
        var earned = workedDays / (decimal)divisor;

        return new(
            threshold,
            eligibilityDays,
            workedDays,
            daysCountedTowardThreshold,
            divisor,
            eligible,
            earned,
            eligible ? earned : 0m,
            qualifyingSeparation ? earned : 0m);
    }

    public static TamilNaduEarnedLeaveResult EvaluateTamilNadu(DateOnly continuousServiceStart,
                                                               DateOnly through,
                                                               IReadOnlyList<TamilNaduServiceInterruption>
                                                                   interruptions)
    {
        if (continuousServiceStart > through)
            throw new ArgumentOutOfRangeException(nameof(continuousServiceStart));

        var firstAnniversary = continuousServiceStart.AddYears(1);
        var years = ServiceYears(continuousServiceStart, through);
        var periodStart = continuousServiceStart.AddYears(years);
        var periodsRequiringReview = interruptions
                                     .Where(day => day.Date < periodStart)
                                     .GroupBy(day
                                         => continuousServiceStart.AddYears(
                                             ServiceYears(continuousServiceStart, day.Date)))
                                     .Select(period => new TamilNaduInterruptedPeriod(
                                         period.Key,
                                         period.Count(day
                                             => day.Kind ==
                                                TamilNaduServiceInterruptionKind.SicknessAccidentOrAuthorisedLeave),
                                         period.Count(day
                                             => day.Kind == TamilNaduServiceInterruptionKind.InvoluntaryUnemployment),
                                         period.Count(day => day.Kind == TamilNaduServiceInterruptionKind.Other)))
                                     .Where(period => period.AuthorisedAbsenceDays > 90 ||
                                                      period.InvoluntaryUnemploymentDays > 30 ||
                                                      period.OtherInterruptionDays > 0)
                                     .OrderBy(period => period.ServicePeriodStart).ToArray();

        if (through < firstAnniversary)
            return new(firstAnniversary, null, null, 0m, 45m, periodsRequiringReview);

        return new(
            firstAnniversary,
            periodStart,
            continuousServiceStart.AddYears(years + 1),
            periodsRequiringReview.Length == 0 ? 12m : 0m,
            45m,
            periodsRequiringReview);
    }

    private static int ServiceYears(DateOnly start, DateOnly through)
    {
        var years = through.Year - start.Year;

        return start.AddYears(years) <= through ? years : years - 1;
    }
}