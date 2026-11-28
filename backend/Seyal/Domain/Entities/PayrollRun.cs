using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class PayrollRun : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Guid? PayScheduleId { get; set; }
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public PayrollRunType PayrollType { get; set; } = PayrollRunType.Regular;
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
    public DateOnly PayDate { get; set; }
    public int TotalEmployeesProcessed { get; set; }
    public decimal TotalGrossPay { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetPay { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;

    public Organization Organization { get; set; } = null!;
    public ICollection<PaySlip> PaySlips { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    Guid? IOrgScoped.BranchId => BranchId;
}