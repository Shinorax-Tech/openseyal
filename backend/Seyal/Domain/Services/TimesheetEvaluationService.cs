using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public interface ITimesheetEvaluationService
{
    AttendanceStatus EvaluateDailyStatus(DateOnly date,
                                         int totalMinutesWorked,
                                         TimeOnly? firstClockInTime,
                                         WorkWeekProfile? workWeekProfile,
                                         IEnumerable<PublicHoliday> publicHolidays,
                                         Shift? shift,
                                         bool isApprovedWfh = false);
}

public class TimesheetEvaluationService : ITimesheetEvaluationService
{
    public AttendanceStatus EvaluateDailyStatus(DateOnly date,
                                                int totalMinutesWorked,
                                                TimeOnly? firstClockInTime,
                                                WorkWeekProfile? workWeekProfile,
                                                IEnumerable<PublicHoliday> publicHolidays,
                                                Shift? shift,
                                                bool isApprovedWfh = false)
    {
        var isMandatoryHoliday = publicHolidays.Any(h => h.Date == date && h.Type == PublicHolidayType.Mandatory);

        var effectiveProfile = workWeekProfile ?? new WorkWeekProfile();
        var occurrence = (date.Day - 1) / 7 + 1;
        var workingOccurrences = effectiveProfile.GetWorkingOccurrences(date.DayOfWeek);
        var isRestDay = !workingOccurrences.Contains(occurrence);

        if (totalMinutesWorked > 0 || firstClockInTime.HasValue)
        {
            if (isApprovedWfh)
                return AttendanceStatus.WorkFromHome;

            if (isMandatoryHoliday || isRestDay)
                return AttendanceStatus.Present;

            if (shift != null && firstClockInTime.HasValue)
            {
                var expectedStart = shift.StartTime.AddMinutes(shift.GracePeriodMinutes);

                if (firstClockInTime.Value > expectedStart)
                    return AttendanceStatus.Late;
            }

            return AttendanceStatus.Present;
        }

        if (isMandatoryHoliday)
            return AttendanceStatus.Holiday;

        if (isRestDay)
            return AttendanceStatus.RestDay;

        return AttendanceStatus.Absent;
    }
}