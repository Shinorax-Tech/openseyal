using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class LeaveTransaction : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped,
                                IEmployeeDatedRecord
{
    public LeaveType LeaveType { get; set; }
    public LeaveTransactionType Type { get; set; }

    // Positive = credit, negative = debit
    public decimal Change { get; set; }
    public decimal? OrganizationEarnedChange { get; set; }

    // Optional reference to the Leaves record that triggered this transaction
    public Guid? ReferenceId { get; set; }
    public string? Note { get; set; }

    [EmployeeHistoryDate]
    public DateOnly? AttributionDate { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}