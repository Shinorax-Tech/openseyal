namespace Seyal.Domain.Entities;

public sealed record ShiftWorkingPeriod
{
    public TimeOnly StartTime { get; set; }
    public int StartDayOffset { get; set; }
    public TimeOnly EndTime { get; set; }
    public int EndDayOffset { get; set; }
}

/// <summary>Schedule edits take effect on the effective organization's local date; prior dates retain their version.</summary>
public sealed record ShiftScheduleVersion
{
    public DateOnly EffectiveFrom { get; set; }
    public string Name { get; set; } = "";
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsFlexibleHours { get; set; }
    public List<ShiftWorkingPeriod> WorkingPeriods { get; set; } = [];
    public int? ExpectedMinutes { get; set; }
    public int CheckoutGraceMinutes { get; set; } = 120;
    public int MaximumOpenMinutes { get; set; } = 1440;
}