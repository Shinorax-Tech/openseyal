using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public class LeaveCalculationDay
{
    public DateOnly Date { get; set; }
    public decimal Cost { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class LeaveCalculationResult
{
    public decimal TotalDeductibleDays { get; set; }
    public List<LeaveCalculationDay> Days { get; set; } = [];
    public List<string> AppliedHolidays { get; set; } = [];
    public int RestDaysSkipped { get; set; }
}

public interface ILeaveCalculationEngine
{
    /// <summary>
    /// Calculates the exact leave cost based on work week profiles and public holidays.
    /// This is a pure domain function (no database calls).
    /// </summary>
    LeaveCalculationResult CalculateLeaveCost(DateOnly startDate,
                                              DateOnly endDate,
                                              LeaveType leaveType,
                                              bool isHalfDay,
                                              WorkWeekProfile workWeekProfile,
                                              IEnumerable<PublicHoliday> publicHolidays);
}

public class LeaveCalculationEngine : ILeaveCalculationEngine
{
    public LeaveCalculationResult CalculateLeaveCost(DateOnly startDate,
                                                     DateOnly endDate,
                                                     LeaveType leaveType,
                                                     bool isHalfDay,
                                                     WorkWeekProfile workWeekProfile,
                                                     IEnumerable<PublicHoliday> publicHolidays)
    {
        if (endDate < startDate)
            throw new ArgumentException("EndDate cannot be earlier than StartDate.");

        if (isHalfDay && startDate != endDate)
            throw new ArgumentException("Half-day leaves can only be requested for a single date.");

        var result = new LeaveCalculationResult();

        var holidayDict = publicHolidays
                          .GroupBy(h => h.Date)
                          .ToDictionary(
                              g => g.Key,
                              g => g.OrderByDescending(h => h.BranchId.HasValue).First());

        for (var currentDate = startDate; currentDate <= endDate; currentDate = currentDate.AddDays(1))
        {
            var isHoliday = holidayDict.TryGetValue(currentDate, out var holiday);

            // Mandatory Public Holiday Check (Cost = 0)
            if (isHoliday && holiday!.Type == PublicHolidayType.Mandatory)
            {
                result.AppliedHolidays.Add(holiday.Name);
                result.Days.Add(new() { Date = currentDate, Cost = 0m, Reason = $"Holiday: {holiday.Name}" });

                continue; // Shield the balance, cost = 0
            }

            // Work Week Profile Check (Weekends/Rest Days, Cost = 0)
            var occurrence = (currentDate.Day - 1) / 7 + 1;
            var workingOccurrences = workWeekProfile.GetWorkingOccurrences(currentDate.DayOfWeek);

            if (!workingOccurrences.Contains(occurrence))
            {
                result.RestDaysSkipped++;
                result.Days.Add(new() { Date = currentDate, Cost = 0m, Reason = "Weekend" });

                continue; // Shield the balance, cost = 0
            }

            // Optional Holiday Checks
            if (leaveType == LeaveType.OptionalHoliday)
            {
                if (!isHoliday || holiday!.Type != PublicHolidayType.Optional)
                {
                    throw new ApiException(
                        400,
                        $"Cannot request Optional Holiday leave on {currentDate:yyyy-MM-dd} because no Optional Public Holiday is defined for this date.");
                }

                // If it IS an Optional Holiday and they requested it, it counts as taking a leave day.
                result.TotalDeductibleDays += isHalfDay ? 0.5m : 1.0m;
                result.Days.Add(
                    new()
                    {
                        Date = currentDate, Cost = isHalfDay ? 0.5m : 1.0m, Reason = $"Holiday: {holiday.Name}"
                    });

                continue;
            }

            // (If the current date is an Optional Holiday, but they requested regular Earned/Sick leave, 
            // we ignore the holiday and treat it as a normal day to check against weekends).

            // Charge the Balance
            result.TotalDeductibleDays += isHalfDay ? 0.5m : 1.0m;
            result.Days.Add(
                new()
                {
                    Date = currentDate, Cost = isHalfDay ? 0.5m : 1.0m, Reason = "WorkingDay"
                });
        }

        return result;
    }
}