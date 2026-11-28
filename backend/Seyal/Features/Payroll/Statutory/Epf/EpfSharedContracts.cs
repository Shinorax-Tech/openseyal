using FluentValidation;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Statutory.Epf;

[ApiResource("EpfConfigurations")]
public class EpfResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string RegistrationNumber { get; set; } = string.Empty;
    public StatutoryDeductionCycle DeductionCycle { get; set; }

    [ApiField(Label = "Consider Earned Salary for EPF")]
    public bool ConsiderEarnedSalaryForEpf { get; set; }

    [ApiField(Label = "Employee Restricted Basic Enabled")]
    public bool IsEmployeeRestrictedBasicEnabled { get; set; }

    [ApiField(Label = "Employer Restricted Basic Enabled")]
    public bool IsEmployerRestrictedBasicEnabled { get; set; }

    [ApiField(Label = "Prorate Restricted Basic")]
    public bool CanProRateRestrictedBasic { get; set; }

    [ApiField(Label = "Allow Restricted Basic Override")]
    public bool CanOverrideRestrictedBasic { get; set; }

    public decimal EpfEmployeeContributionRate { get; set; }
    public decimal EpfEmployerContributionRate { get; set; }
    public decimal EpsEmployerContributionRate { get; set; }
    public int EpsSeniorCategoryAge { get; set; }
    public decimal EpfEmployerContributionForSeniorCategoryRate { get; set; }
    public decimal EpsEmployerContributionForSeniorCategoryRate { get; set; }

    [ApiField(Label = "Employer Contribution Included in CTC")]
    public bool IsEmployerContributionIncludedCtc { get; set; }

    [ApiField(Label = "Employer Contribution Included in Salary Structure")]
    public bool IsEmployerContributionIncludedSalaryStructure { get; set; }

    [ApiField(Label = "Admin Charges Included in CTC")]
    public bool IsAdminChargesIncludedCtc { get; set; }

    [ApiField(Label = "Admin Charges Included in Salary Structure")]
    public bool IsAdminChargesIncludedSalaryStructure { get; set; }

    public decimal EpfAdminChargesEmployerContributionRate { get; set; }

    [ApiField(Label = "EDLI Included in CTC")]
    public bool IsEdliIncludedCtc { get; set; }

    [ApiField(Label = "EDLI Included in Salary Structure")]
    public bool IsEdliIncludedSalaryStructure { get; set; }

    public decimal EdliEmployerContributionRate { get; set; }

    [ApiField(Label = "Enable EDLI/PF Admin Charges in CTC")]
    public bool CanEnableEdliPfAdminChargesInCtc { get; set; }

    [ApiField(Label = "Enable EDLI/PF Admin Charges in Salary Structure")]
    public bool CanEnableEdliPfAdminChargesInSalaryStructure { get; set; }

    [ApiField(Label = "Subsidy Applicable for Both Contributions")]
    public bool IsSubsidyApplicableForBothContributions { get; set; }

    [ApiField(Label = "Eligible for ABRY Scheme")]
    public bool IsEligibleForAbryScheme { get; set; }

    [ApiField(Label = "Active")]
    public bool IsActive { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpsertEpfRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string RegistrationNumber { get; set; } = string.Empty;
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public bool ConsiderEarnedSalaryForEpf { get; set; }
    public bool IsEmployeeRestrictedBasicEnabled { get; set; }
    public bool IsEmployerRestrictedBasicEnabled { get; set; }
    public bool CanProRateRestrictedBasic { get; set; }
    public bool CanOverrideRestrictedBasic { get; set; }
    public decimal EpfEmployeeContributionRate { get; set; }
    public decimal EpfEmployerContributionRate { get; set; }
    public decimal EpsEmployerContributionRate { get; set; }
    public int EpsSeniorCategoryAge { get; set; }
    public decimal EpfEmployerContributionForSeniorCategoryRate { get; set; }
    public decimal EpsEmployerContributionForSeniorCategoryRate { get; set; }
    public bool IsEmployerContributionIncludedCtc { get; set; }
    public bool IsEmployerContributionIncludedSalaryStructure { get; set; }
    public bool IsAdminChargesIncludedCtc { get; set; }
    public bool IsAdminChargesIncludedSalaryStructure { get; set; }
    public decimal EpfAdminChargesEmployerContributionRate { get; set; }
    public bool IsEdliIncludedCtc { get; set; }
    public bool IsEdliIncludedSalaryStructure { get; set; }
    public decimal EdliEmployerContributionRate { get; set; }
    public bool CanEnableEdliPfAdminChargesInCtc { get; set; }
    public bool CanEnableEdliPfAdminChargesInSalaryStructure { get; set; }
    public bool IsSubsidyApplicableForBothContributions { get; set; }
    public bool IsEligibleForAbryScheme { get; set; }
    public bool IsActive { get; set; }
}

public class UpsertEpfValidator : Validator<UpsertEpfRequest>
{
    public UpsertEpfValidator()
    {
        RuleFor(x => x.RegistrationNumber).MaximumLength(50);
        RuleFor(x => x.DeductionCycle).IsInEnum();
        RuleFor(x => x.EpfEmployeeContributionRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EpfEmployerContributionRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EpsEmployerContributionRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EpsSeniorCategoryAge).GreaterThan(0);
        RuleFor(x => x.EpfEmployerContributionForSeniorCategoryRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EpsEmployerContributionForSeniorCategoryRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EpfAdminChargesEmployerContributionRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EdliEmployerContributionRate).InclusiveBetween(0, 100);
    }
}