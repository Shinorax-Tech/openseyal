using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class PaySchedule : BaseEntity, ICanSoftDelete
{
    public PayScheduleType PayScheduleType { get; set; } = PayScheduleType.Monthly;
    public PayDayType PayDay { get; set; } = PayDayType.EndOfTheMonth;
    public int? CustomPayDay { get; set; }
    public WorkingDaysCalculationType WorkingDaysCalculationType { get; set; }
    public int? FixedWorkingDays { get; set; }
    public bool IncludeHolidays { get; set; }
    public bool IncludeWeekends { get; set; }

    public MidMonthJoinBehavior MidMonthJoinBehavior { get; set; } = MidMonthJoinBehavior.ProcessInCurrentCycle;
    public int? DeferralCutoffDay { get; set; }

    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}