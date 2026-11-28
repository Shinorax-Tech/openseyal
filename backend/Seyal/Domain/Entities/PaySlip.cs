using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class PaySlip : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    public Guid? PayrollRunId { get; set; }
    public Guid? EmployeeSeparationId { get; set; }
    public EmployeeSeparation? EmployeeSeparation { get; set; }
    public Guid SalaryId { get; set; }

    // Historical link to where this money was actually deposited
    public Guid? BankDetailId { get; set; }

    public DateOnly PayPeriodStart { get; set; }

    [EmployeeHistoryDate]
    public DateOnly PayPeriodEnd { get; set; }

    public PayslipStatus Status { get; set; } = PayslipStatus.Draft;

    // Proration Data
    public decimal TotalLopDays { get; set; }
    public decimal AppliedDivisor { get; set; }

    // High-level aggregates (detailed breakdown is in LineItems)
    public decimal GrossPay { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetPay { get; set; }

    public PayrollRun? PayrollRun { get; set; }
    public BankDetail? BankDetail { get; set; }
    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Salary Salary { get; set; } = null!;

    public ICollection<PaySlipLineItem> LineItems { get; set; } = [];
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public Guid OrganizationId { get; set; }
}