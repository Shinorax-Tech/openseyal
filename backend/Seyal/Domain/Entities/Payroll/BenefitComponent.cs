using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class BenefitComponent : BaseEntity, ICanSoftDelete
{
    public string BenefitName { get; set; } = string.Empty;
    public BenefitPlan BenefitPlan { get; set; }
    public BenefitCategory BenefitCategory { get; set; }
    public bool IsPreTax { get; set; }
    public bool IsOneTime { get; set; }
    public bool IsProRata { get; set; }
    public bool IsSuperannuationBenefit { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public TaxExemptionSubType TaxExemptionSubType { get; set; }
    public TaxExemptSection TaxExemptSection { get; set; }
    public bool CanAllowEmployerContribution { get; set; }
    public bool CanAllowEmployeeContribution { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}