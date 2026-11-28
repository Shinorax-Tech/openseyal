using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Statutory;

public class EpfConfiguration : BaseEntity, ICanSoftDelete
{
    public string RegistrationNumber { get; set; } = string.Empty;
    public StatutoryDeductionCycle DeductionCycle { get; set; } = StatutoryDeductionCycle.Monthly;
    public bool ConsiderEarnedSalaryForEpf { get; set; }
    public bool IsEmployeeRestrictedBasicEnabled { get; set; }
    public bool IsEmployerRestrictedBasicEnabled { get; set; }
    public bool CanProRateRestrictedBasic { get; set; }
    public bool CanOverrideRestrictedBasic { get; set; }
    public decimal EpfEmployeeContributionRate { get; set; } = 12.0m;
    public decimal EpfEmployerContributionRate { get; set; } = 3.67m;
    public decimal EpsEmployerContributionRate { get; set; } = 8.33m;
    public int EpsSeniorCategoryAge { get; set; } = 58;
    public decimal EpfEmployerContributionForSeniorCategoryRate { get; set; } = 12.0m;
    public decimal EpsEmployerContributionForSeniorCategoryRate { get; set; } = 0.0m;
    public bool IsEmployerContributionIncludedCtc { get; set; }
    public bool IsEmployerContributionIncludedSalaryStructure { get; set; }
    public bool IsAdminChargesIncludedCtc { get; set; }
    public bool IsAdminChargesIncludedSalaryStructure { get; set; }
    public decimal EpfAdminChargesEmployerContributionRate { get; set; } = 0.5m;
    public bool IsEdliIncludedCtc { get; set; }
    public bool IsEdliIncludedSalaryStructure { get; set; }
    public decimal EdliEmployerContributionRate { get; set; } = 0.5m;
    public bool CanEnableEdliPfAdminChargesInCtc { get; set; }
    public bool CanEnableEdliPfAdminChargesInSalaryStructure { get; set; }
    public bool IsSubsidyApplicableForBothContributions { get; set; }
    public bool IsEligibleForAbryScheme { get; set; }
    public bool IsActive { get; set; }
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}