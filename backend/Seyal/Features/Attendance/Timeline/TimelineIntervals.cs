namespace Seyal.Features.Attendance.Timeline;

/// <summary>All interval arithmetic stays in ticks until the final integer-minute projection.</summary>
internal static class TimelineIntervals
{
    public static List<AttendanceWorkingInterval> Union(IEnumerable<AttendanceWorkingInterval> intervals)
    {
        var result = new List<AttendanceWorkingInterval>();

        foreach (var item in intervals.Where(i => i.EndAt > i.StartAt).OrderBy(i => i.StartAt))
        {
            if (result.Count == 0 || result[^1].EndAt < item.StartAt)
                result.Add(item);
            else if (item.EndAt > result[^1].EndAt)
                result[^1] = result[^1] with { EndAt = item.EndAt };
        }

        return result;
    }

    public static List<AttendanceWorkingInterval> Except(IEnumerable<AttendanceWorkingInterval> source,
                                                         IEnumerable<AttendanceWorkingInterval> exclusions)
    {
        var result = Union(source);

        foreach (var cut in Union(exclusions))
        {
            var next = new List<AttendanceWorkingInterval>();

            foreach (var item in result)
            {
                if (cut.EndAt <= item.StartAt || cut.StartAt >= item.EndAt)
                {
                    next.Add(item);

                    continue;
                }
                if (cut.StartAt > item.StartAt)
                    next.Add(new(item.StartAt, cut.StartAt));
                if (cut.EndAt < item.EndAt)
                    next.Add(new(cut.EndAt, item.EndAt));
            }
            result = next;
        }

        return result;
    }

    public static int Minutes(IEnumerable<AttendanceWorkingInterval> intervals, int cap = int.MaxValue)
        => (int)Math.Min(cap, Union(intervals).Sum(i => (i.EndAt - i.StartAt).Ticks) / TimeSpan.TicksPerMinute);
}