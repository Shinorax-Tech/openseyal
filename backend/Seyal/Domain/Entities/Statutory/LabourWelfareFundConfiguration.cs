using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Statutory;

public class LabourWelfareFundConfiguration : BaseEntity, ICanSoftDelete
{
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public decimal EmployeeContributionAmount { get; set; }
    public decimal EmployerContributionAmount { get; set; }
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}