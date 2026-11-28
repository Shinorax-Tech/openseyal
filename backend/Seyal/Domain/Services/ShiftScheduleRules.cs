using Seyal.Domain.Entities;

namespace Seyal.Domain.Services;

public static class ShiftScheduleRules
{
    public static bool AreValid(IReadOnlyList<ShiftWorkingPeriod> periods)
    {
        if (periods.Count > 24)
            return false;

        var end = TimeSpan.Zero;

        foreach (var p in periods)
        {
            if (p.StartDayOffset is < 0 or > 1 || p.EndDayOffset is < 0 or > 2)
                return false;

            var start = TimeSpan.FromDays(p.StartDayOffset) + p.StartTime.ToTimeSpan();
            var next = TimeSpan.FromDays(p.EndDayOffset) + p.EndTime.ToTimeSpan();

            if (start < end || next <= start || next > TimeSpan.FromDays(2))
                return false;

            end = next;
        }

        return true;
    }

    public static ShiftScheduleVersion Capture(Shift s, DateOnly from)
        => new()
        {
            EffectiveFrom = from, Name = s.Name, StartTime = s.StartTime, EndTime = s.EndTime,
            IsFlexibleHours = s.IsFlexibleHours, ExpectedMinutes = s.ExpectedMinutes,
            CheckoutGraceMinutes = s.CheckoutGraceMinutes, MaximumOpenMinutes = s.MaximumOpenMinutes,
            WorkingPeriods = s.WorkingPeriods.Select(p => p with { }).ToList()
        };

    public static ShiftScheduleVersion Resolve(Shift s, DateOnly date)
        => s.ScheduleVersions.Where(v => v.EffectiveFrom <= date).OrderByDescending(v => v.EffectiveFrom)
            .FirstOrDefault() ??
           Capture(s, DateOnly.MinValue);
}