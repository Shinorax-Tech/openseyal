using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;

namespace Seyal.Features.Attendance.Timeline;

public static class TimelineScheduleResolver
{
    public static AttendanceTimelineSchedule Resolve(DateOnly date,
                                                     TimeZoneInfo timezone,
                                                     Shift? shift,
                                                     WorkWeekProfile? profile,
                                                     bool holiday,
                                                     decimal leaveDays,
                                                     DateTime? leaveStart,
                                                     DateTime? leaveEnd)
    {
        var version = shift == null ? null : ShiftScheduleRules.Resolve(shift, date);
        var result = new AttendanceTimelineSchedule { ShiftId = shift?.Id, ShiftName = version?.Name };

        if (holiday)
        {
            result.Kind = AttendanceScheduleKind.Holiday;
            result.ExpectedMinutes = 0;

            return result;
        }

        if (IsRestDay(date, profile ?? new WorkWeekProfile()))
        {
            result.Kind = AttendanceScheduleKind.RestDay;
            result.ExpectedMinutes = 0;

            return result;
        }

        if (leaveDays >= 1)
        {
            result.Kind = AttendanceScheduleKind.Leave;
            result.ExpectedMinutes = 0;

            return result;
        }

        if (version == null)
        {
            result.Kind = AttendanceScheduleKind.Unconfigured;

            return result;
        }

        if (version.IsFlexibleHours)
        {
            result.Kind = leaveDays > 0 ? AttendanceScheduleKind.Leave : AttendanceScheduleKind.Flexible;
            result.ExpectedMinutes = version.ExpectedMinutes.HasValue
                                         ? (int)Math.Round(
                                             version.ExpectedMinutes.Value * (1 - Math.Clamp(leaveDays, 0, 1)))
                                         : null;

            return result;
        }
        var periods = version.WorkingPeriods.Count > 0
                          ? version.WorkingPeriods
                          : version.StartTime != version.EndTime
                              ?
                              [
                                  new()
                                  {
                                      StartTime = version.StartTime, EndTime = version.EndTime,
                                      EndDayOffset = version.EndTime < version.StartTime ? 1 : 0
                                  }
                              ]
                              : new List<ShiftWorkingPeriod>();

        if (periods.Count == 0)
        {
            result.Kind = AttendanceScheduleKind.Unconfigured;

            return result;
        }

        foreach (var period in periods)
        {
            // A wall time without an offset cannot safely select either side of a DST fold/gap.
            var start = ToUtc(date.AddDays(period.StartDayOffset), period.StartTime, timezone);
            var end = ToUtc(date.AddDays(period.EndDayOffset), period.EndTime, timezone);

            if (start == null || end == null || end <= start)
            {
                result.Kind = AttendanceScheduleKind.Unconfigured;
                result.WorkingPeriods.Clear();

                return result;
            }
            result.WorkingPeriods.Add(new(start.Value, end.Value));
        }
        result.Kind = AttendanceScheduleKind.Scheduled;
        result.ExpectedMinutes = TimelineIntervals.Minutes(result.WorkingPeriods);

        if (leaveDays > 0)
        {
            result.Kind = AttendanceScheduleKind.Leave;

            if (leaveStart.HasValue && leaveEnd > leaveStart)
            {
                result.WorkingPeriods = TimelineIntervals.Except(
                    result.WorkingPeriods,
                    [new(leaveStart.Value, leaveEnd.Value)]);
                result.ExpectedMinutes = TimelineIntervals.Minutes(result.WorkingPeriods);
            }
            else
            {
                result.ExpectedMinutes = (int)(result.ExpectedMinutes.Value * (1 - leaveDays));
                result.WorkingPeriods.Clear();
            }
        }

        return result;
    }

    public static DateTime? ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo timezone)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);

        return timezone.IsInvalidTime(local) || timezone.IsAmbiguousTime(local)
                   ? null
                   : TimeZoneInfo.ConvertTimeToUtc(local, timezone);
    }

    private static bool IsRestDay(DateOnly date, WorkWeekProfile profile)
    {
        var days = profile.GetWorkingOccurrences(date.DayOfWeek);

        return !days.Contains((date.Day - 1) / 7 + 1);
    }
}