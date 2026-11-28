using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class PayrollAdjustment : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped,
                                 IEmployeeDatedRecord
{
    [EmployeeHistoryDate]
    public DateOnly AttributionDate { get; set; }

    public PayslipLineItemType AdjustmentType { get; set; } // Identifies if it's an Earning or Deduction

    // Nullable foreign keys since it will only use one of these based on the AdjustmentType
    public Guid? EarningComponentId { get; set; }
    public Guid? DeductionComponentId { get; set; }

    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;

    // Binds this adjustment to a specific payroll cycle
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }

    // Navigations
    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public EarningComponent? EarningComponent { get; set; }
    public DeductionComponent? DeductionComponent { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}