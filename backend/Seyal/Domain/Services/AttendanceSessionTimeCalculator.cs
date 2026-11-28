using Seyal.Domain.Entities;

namespace Seyal.Domain.Services;

public static class AttendanceSessionTimeCalculator
{
    public static int CalculateUnionMinutes(IEnumerable<AttendanceSession> sessions)
    {
        var intervals = sessions
                        .Where(s => s.CheckOut.HasValue && s.CheckOut.Value > s.CheckIn)
                        .Select(s => (Start: s.CheckIn, End: s.CheckOut!.Value))
                        .OrderBy(i => i.Start)
                        .ToList();

        if (intervals.Count == 0)
            return 0;

        var totalTicks = 0L;
        var mergedStart = intervals[0].Start;
        var mergedEnd = intervals[0].End;

        foreach (var interval in intervals.Skip(1))
        {
            if (interval.Start <= mergedEnd)
            {
                if (interval.End > mergedEnd)
                    mergedEnd = interval.End;

                continue;
            }

            totalTicks += (mergedEnd - mergedStart).Ticks;
            mergedStart = interval.Start;
            mergedEnd = interval.End;
        }

        totalTicks += (mergedEnd - mergedStart).Ticks;

        return (int)Math.Min(totalTicks / TimeSpan.TicksPerMinute, 24 * 60);
    }
}