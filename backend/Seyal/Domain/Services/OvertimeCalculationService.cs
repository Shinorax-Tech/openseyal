using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public class OvertimeCalculationContext
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }

    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }

    public OvertimePolicy OvertimePolicy { get; set; } = null!;
    public AttendancePolicy AttendancePolicy { get; set; } = null!;

    public WorkWeekProfile? WorkWeekProfile { get; set; }
    public List<PublicHoliday> PublicHolidays { get; set; } = [];

    public List<TimeSheet> TimeSheets { get; set; } = [];

    // Calculated beforehand by the PayrollEngine or SalaryService
    // Formula: Basic (or Gross) / Divisor / FullDayHours
    public decimal HourlyRate { get; set; }

    // Remaining allowance when payroll evaluates dated schedules separately within a month.
    public decimal? AvailableOvertimeHours { get; set; }

    // The specific component ID used for Overtime Pay (if Monetary)
    public Guid? OvertimeEarningComponentId { get; set; }
}

public class OvertimeCalculationResult
{
    public decimal TotalApprovedOvertimeHours { get; set; }

    // Populated if CompensationType is Monetary or Both
    public PayrollAdjustment? MonetaryAdjustment { get; set; }

    // Populated if CompensationType is TimeOffInLieu or Both
    public LeaveTransaction? ToilTransaction { get; set; }
}

public interface IOvertimeCalculationService
{
    /// <summary>
    /// Evaluates timesheets for a given period and generates necessary payroll adjustments or leave credits.
    /// </summary>
    OvertimeCalculationResult CalculateOvertime(OvertimeCalculationContext context);
}

public class OvertimeCalculationService : IOvertimeCalculationService
{
    public OvertimeCalculationResult CalculateOvertime(OvertimeCalculationContext context)
    {
        if (!context.OvertimePolicy.IsEnabled)
            return new() { TotalApprovedOvertimeHours = 0 };

        var totalQualifyingOvertimeHours = 0m;

        foreach (var timeSheet in context.TimeSheets)
        {
            // WFH attendance is a present workday for overtime purposes when hours were observed.
            if ((timeSheet.Status != AttendanceStatus.Present &&
                 timeSheet.Status != AttendanceStatus.WorkFromHome) ||
                !timeSheet.HoursObserved.HasValue)
                continue;

            var hoursWorked = timeSheet.HoursObserved.Value;
            var expectedHours = context.AttendancePolicy.FullDayHours;

            // Check if the current timesheet day is a rest day or mandatory holiday
            var isHoliday =
                context.PublicHolidays.Any(h => h.Date == timeSheet.Date && h.Type == PublicHolidayType.Mandatory);
            var isRestDay = false;

            if (context.WorkWeekProfile != null)
            {
                var occurrence = (timeSheet.Date.Day - 1) / 7 + 1;
                var workingOccurrences = context.WorkWeekProfile.GetWorkingOccurrences(timeSheet.Date.DayOfWeek);
                isRestDay = !workingOccurrences.Contains(occurrence);
            }

            if (isHoliday || isRestDay)
                expectedHours = 0m; // Entire shift counts as OT on an off-day

            if (hoursWorked <= expectedHours)
                continue;

            var extraHours = hoursWorked - expectedHours;
            var extraMinutes = extraHours * 60m;

            // Assumption: MinimumMinutesToQualify applies per day/shift to prevent micro-claims of 5 minutes.
            if (extraMinutes >= context.OvertimePolicy.MinimumMinutesToQualify)
                totalQualifyingOvertimeHours += extraHours;
        }

        // Cap the maximum overtime hours allowed per month
        var approvedOvertimeHours = Math.Min(
            totalQualifyingOvertimeHours,
            Math.Min(
                context.OvertimePolicy.MaxOvertimeHoursPerMonth,
                context.AvailableOvertimeHours ?? decimal.MaxValue));

        if (approvedOvertimeHours <= 0)
            return new() { TotalApprovedOvertimeHours = 0 };

        var result = new OvertimeCalculationResult
        {
            TotalApprovedOvertimeHours = approvedOvertimeHours
        };

        // Handle Monetary Payout
        if (context.OvertimePolicy.CompensationType is OvertimeCompensationType.Monetary or
                                                       OvertimeCompensationType.Both)
        {
            if (context.OvertimeEarningComponentId == null)
            {
                throw new InvalidOperationException(
                    "OvertimeEarningComponentId must be provided to calculate monetary overtime.");
            }

            var monetaryAmount = approvedOvertimeHours * context.HourlyRate * context.OvertimePolicy.PayoutMultiplier;

            result.MonetaryAdjustment = new()
            {
                OrganizationId = context.OrganizationId,
                EmployeeId = context.EmployeeId,
                AdjustmentType = PayslipLineItemType.Earning,
                EarningComponentId = context.OvertimeEarningComponentId.Value,
                Amount = Math.Round(monetaryAmount, 2),
                Reason = $"Overtime Payout for {approvedOvertimeHours:F2} hours",
                PayPeriodStart = context.PeriodStart,
                PayPeriodEnd = context.PeriodEnd
            };
        }

        // 2. Handle Time Off In Lieu (TOIL)
        if (context.OvertimePolicy.CompensationType is OvertimeCompensationType.TimeOffInLieu or
                                                       OvertimeCompensationType.Both)
        {
            // Convert hours to leave days based on the expected full day hours
            var daysToCredit = approvedOvertimeHours / context.AttendancePolicy.FullDayHours;

            result.ToilTransaction = new()
            {
                OrganizationId = context.OrganizationId,
                EmployeeId = context.EmployeeId,
                LeaveType = LeaveType.CompOff, // Usually credited to CompOff
                Type = LeaveTransactionType.Credit,
                Change = Math.Round(daysToCredit, 2),
                Note =
                    $"Overtime TOIL credit for {approvedOvertimeHours:F2} hours worked between {context.PeriodStart} and {context.PeriodEnd}"
            };
        }

        return result;
    }
}