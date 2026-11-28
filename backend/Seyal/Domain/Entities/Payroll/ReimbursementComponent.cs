using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class ReimbursementComponent : BaseEntity, ICanSoftDelete
{
    public string DisplayName { get; set; } = string.Empty;
    public ReimbursementType ReimbursementType { get; set; }
    public decimal MaxLimit { get; set; }
    public CarryForwardOption CarryForwardOption { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public bool IsFbpComponent { get; set; }
    public bool IsOptIn { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}