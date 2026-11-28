using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class SalaryRevision : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    [EmployeeHistoryDate]
    public DateOnly EffectiveFrom { get; set; }

    public DateOnly PayoutMonth { get; set; }
    public decimal PreviousCtc { get; set; }
    public decimal RevisedCtc { get; set; }
    public RevisionStatus RevisionStatus { get; set; } = RevisionStatus.Pending;
    public string NewSalaryCalculationType { get; set; } = string.Empty;
    public string OldSalaryCalculationType { get; set; } = string.Empty;
    public decimal ChangeInPercentage { get; set; }
    public List<SalaryRevisionComponentSnapshot> Components { get; set; } = [];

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