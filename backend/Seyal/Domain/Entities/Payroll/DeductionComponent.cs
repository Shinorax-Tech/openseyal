using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class DeductionComponent : BaseEntity, ICanSoftDelete
{
    public string DeductionName { get; set; } = string.Empty;
    public DeductionType DeductionType { get; set; }
    public bool IsRecurring { get; set; }
    public bool IsPreTax { get; set; }
    public bool IsUserConfigurable { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}