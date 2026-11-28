using System.Linq.Expressions;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Components.Benefits;

[ApiResource("BenefitComponents")]
public class BenefitComponentResponse
{
    public static Expression<Func<BenefitComponent, BenefitComponentResponse>> Projection { get; } = c => new()
    {
        DeletedAt = c.DeletedAt,
        Id = c.Id,
        BenefitName = c.BenefitName,
        BenefitPlan = c.BenefitPlan,
        BenefitCategory = c.BenefitCategory,
        IsPreTax = c.IsPreTax,
        IsOneTime = c.IsOneTime,
        IsProRata = c.IsProRata,
        IsSuperannuationBenefit = c.IsSuperannuationBenefit,
        IsIncludedInCtc = c.IsIncludedInCtc,
        IsIncludedInSalaryStructure = c.IsIncludedInSalaryStructure,
        TaxExemptionSubType = c.TaxExemptionSubType,
        TaxExemptSection = c.TaxExemptSection,
        CanAllowEmployerContribution = c.CanAllowEmployerContribution,
        CanAllowEmployeeContribution = c.CanAllowEmployeeContribution,
        Status = c.Status,
        ConcurrencyToken = c.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string BenefitName { get; set; } = string.Empty;
    public BenefitPlan BenefitPlan { get; set; }
    public BenefitCategory BenefitCategory { get; set; }

    [ApiField(Label = "Pre-Tax")]
    public bool IsPreTax { get; set; }

    [ApiField(Label = "One-Time")]
    public bool IsOneTime { get; set; }

    [ApiField(Label = "Prorated")]
    public bool IsProRata { get; set; }

    [ApiField(Label = "Superannuation Benefit")]
    public bool IsSuperannuationBenefit { get; set; }

    [ApiField(Label = "Included in CTC")]
    public bool IsIncludedInCtc { get; set; }

    [ApiField(Label = "Included in Salary Structure")]
    public bool IsIncludedInSalaryStructure { get; set; }

    public TaxExemptionSubType TaxExemptionSubType { get; set; }
    public TaxExemptSection TaxExemptSection { get; set; }

    [ApiField(Label = "Allow Employer Contribution")]
    public bool CanAllowEmployerContribution { get; set; }

    [ApiField(Label = "Allow Employee Contribution")]
    public bool CanAllowEmployeeContribution { get; set; }

    public ComponentStatus Status { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}