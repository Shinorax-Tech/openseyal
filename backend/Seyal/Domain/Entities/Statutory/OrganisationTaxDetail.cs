using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Statutory;

public class OrganisationTaxDetail : BaseEntity, ICanSoftDelete
{
    public string PanNumber { get; set; } = string.Empty;
    public string TanNumber { get; set; } = string.Empty;
    public string TdsCircle { get; set; } = string.Empty;
    public StatutoryDeductionCycle TaxPaymentFrequency { get; set; } = StatutoryDeductionCycle.Monthly;
    public TaxDeductorType DeductorType { get; set; }
    public string AuthorizedPersonName { get; set; } = string.Empty;
    public string AuthorizedPersonFatherName { get; set; } = string.Empty;
    public string AuthorizedPersonDesignation { get; set; } = string.Empty;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}