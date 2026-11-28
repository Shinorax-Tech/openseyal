using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Leave;

public enum EarnedLeaveFirstCredit
{
    FirstEligibleBoundary,
    ProratedFirstPeriod
}

public sealed class EarnedLeaveBenefitSchedule : BaseEntity, IOrgScoped
{
    public Branch? Branch { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public bool InheritOrganization { get; set; }

    public decimal JoiningGrantDays { get; set; }
    public decimal CreditDays { get; set; }
    public AccrualFrequency CreditFrequency { get; set; }
    public int EligibilityAfterDays { get; set; }
    public EarnedLeaveFirstCredit FirstCredit { get; set; }
    public int LeaveYearStartMonth { get; set; }
    public decimal MaxBalanceDays { get; set; }
    public decimal CarryForwardDays { get; set; }
    public bool AllowOrganizationEncashment { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? BranchId { get; set; }
}