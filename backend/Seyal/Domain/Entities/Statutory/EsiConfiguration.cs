using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Statutory;

public class EsiConfiguration : BaseEntity, ICanSoftDelete
{
    public string RegistrationNumber { get; set; } = string.Empty;
    public StatutoryDeductionCycle DeductionCycle { get; set; } = StatutoryDeductionCycle.Monthly;
    public decimal EmployeeContributionRate { get; set; } = 0.75m;
    public decimal EmployerContributionRate { get; set; } = 3.25m;
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public bool CanEnableEmployerEsiInCtc { get; set; }
    public bool IsActive { get; set; }
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}