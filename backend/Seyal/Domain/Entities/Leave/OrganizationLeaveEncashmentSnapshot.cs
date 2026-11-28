namespace Seyal.Domain.Entities.Leave;

public enum OrganizationLeaveEncashmentState
{
    Reserved,
    Consumed,
    Released
}

public sealed class OrganizationLeaveEncashmentSnapshot : BaseEntity
{
    public Guid PaySlipId { get; set; }
    public PaySlip PaySlip { get; set; } = null!;
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid BenefitScheduleId { get; set; }
    public EarnedLeaveBenefitSchedule BenefitSchedule { get; set; } = null!;
    public DateOnly ExitDate { get; set; }
    public decimal Days { get; set; }
    public decimal MonthlyBasic { get; set; }
    public decimal PayoutAmount { get; set; }
    public decimal TaxableAmount { get; set; }
    public OrganizationLeaveEncashmentState State { get; set; }
    public Guid OrganizationId { get; set; }
}