using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Statutory;

public class ProfessionalTaxConfiguration : BaseEntity, ICanSoftDelete
{
    public string LocationName { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public string PtNumber { get; set; } = string.Empty;
    public bool IsProfessionalTaxSupported { get; set; }
    public StatutoryDeductionCycle TaxConfigurationFrequency { get; set; }
    public StatutoryDeductionCycle GrossSalaryConfigurationFrequency { get; set; }
    public ICollection<ProfessionalTaxSlab> Slabs { get; set; } = [];
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}