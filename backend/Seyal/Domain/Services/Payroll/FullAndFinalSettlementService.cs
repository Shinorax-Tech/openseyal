namespace Seyal.Domain.Services.Payroll;

public record GratuityCalculationResult(bool IsEligible,
                                        int YearsOfService,
                                        decimal PayoutAmount,
                                        decimal ExemptAmount,
                                        decimal TaxableAmount);

public record LeaveEncashmentResult(decimal PayoutAmount, decimal ExemptAmount, decimal TaxableAmount);

public interface IFullAndFinalSettlementService
{
    GratuityCalculationResult CalculateGratuity(DateOnly joinedAt,
                                                DateOnly exitDate,
                                                decimal lastDrawnBasic);

    LeaveEncashmentResult CalculateLeaveEncashment(decimal lastDrawnBasic,
                                                   decimal activeEarnedLeaveBalance);

    decimal CalculateNoticePayRecovery(decimal lastDrawnTotalGross,
                                       int requiredNoticeDays,
                                       int actualNoticeServedDays);
}

public class FullAndFinalSettlementService : IFullAndFinalSettlementService
{
    private const decimal MaxGratuityExemption = 2_000_000m;        // ₹20 Lakhs (Corrected from 20_000_000)
    private const decimal MaxLeaveEncashmentExemption = 2_500_000m; // ₹25 Lakhs (Revised Non-Govt Limit)

    public GratuityCalculationResult CalculateGratuity(DateOnly joinedAt, DateOnly exitDate, decimal lastDrawnBasic)
    {
        if (exitDate <= joinedAt)
            return new(false, 0, 0m, 0m, 0m);

        // Calculate exact days of continuous service
        var totalDaysOfService = exitDate.DayNumber - joinedAt.DayNumber;

        // Indian Gratuity Act Eligibility: 4 years and 240 days (approx 1700 days)
        const int eligibilityThresholdDays = 4 * 365 + 240;

        if (totalDaysOfService < eligibilityThresholdDays)
            return new(false, 0, 0m, 0m, 0m);

        // Calculate Years of Service
        // Under the Gratuity Act, > 6 months in the final year is rounded UP to a full year.
        var exactYears = totalDaysOfService / 365.25m;
        var roundedYearsOfService = (int)Math.Round(exactYears, MidpointRounding.AwayFromZero);

        // Formula: (15 days / 26 working days) * Last Drawn Basic * Years of Service
        var gratuityAmount = Math.Round(15m / 26m * lastDrawnBasic * roundedYearsOfService, 2);

        // Exemption Limit (Section 10(10))
        var exemptAmount = Math.Min(gratuityAmount, MaxGratuityExemption);
        var taxableAmount = gratuityAmount - exemptAmount;

        return new(
            true,
            roundedYearsOfService,
            gratuityAmount,
            exemptAmount,
            taxableAmount);
    }

    public LeaveEncashmentResult CalculateLeaveEncashment(decimal lastDrawnBasic, decimal activeEarnedLeaveBalance)
    {
        if (activeEarnedLeaveBalance <= 0 || lastDrawnBasic <= 0)
            return new(0m, 0m, 0m);

        // Formula: (Basic / 30) * Unused Leave Balance
        var perDayBasic = lastDrawnBasic / 30m;
        var encashmentAmount = Math.Round(perDayBasic * activeEarnedLeaveBalance, 2);

        // Exemption Limit (Section 10(10AA))
        // Simplified minimum of: Actual Amount, Statutory Max (₹25L), or 10 Months Basic
        var exemptionLimitBasedOnBasic = lastDrawnBasic * 10m;
        var exemptAmount =
            Math.Min(encashmentAmount, Math.Min(MaxLeaveEncashmentExemption, exemptionLimitBasedOnBasic));
        var taxableAmount = encashmentAmount - exemptAmount;

        return new(encashmentAmount, exemptAmount, taxableAmount);
    }

    public decimal CalculateNoticePayRecovery(decimal lastDrawnTotalGross,
                                              int requiredNoticeDays,
                                              int actualNoticeServedDays)
    {
        var shortfallDays = requiredNoticeDays - actualNoticeServedDays;

        // If they served the full notice or more, no recovery is needed
        if (shortfallDays <= 0)
            return 0m;

        // Formula: (Gross / 30) * Shortfall Days
        var perDayGross = lastDrawnTotalGross / 30m;
        var recoveryAmount = perDayGross * shortfallDays;

        return Math.Round(recoveryAmount, 2);
    }
}