using System.Linq.Expressions;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Components.Earnings;

[ApiResource("EarningComponents")]
public class EarningComponentResponse
{
    public static Expression<Func<EarningComponent, EarningComponentResponse>> Projection { get; } = c => new()
    {
        DeletedAt = c.DeletedAt,
        Id = c.Id,
        DisplayName = c.DisplayName,
        EarningType = c.EarningType,
        ValueType = c.ValueType,
        IsFormulaBasedCalculationSupported = c.IsFormulaBasedCalculationSupported,
        FormulaBasedOn = c.FormulaBasedOn,
        CalculationFormula = c.CalculationFormula,
        IsProRata = c.IsProRata,
        IsIncludedInCtc = c.IsIncludedInCtc,
        IsIncludedInSalaryStructure = c.IsIncludedInSalaryStructure,
        Status = c.Status,
        IsFbpComponent = c.IsFbpComponent,
        IsVariable = c.IsVariable,
        IsIncludedInEpf = c.IsIncludedInEpf,
        EpfInclusionType = c.EpfInclusionType,
        IsIncludedInEsi = c.IsIncludedInEsi,
        IsTaxable = c.IsTaxable,
        ShowInPayslip = c.ShowInPayslip,
        CanCalculateTaxWithoutProjection = c.CanCalculateTaxWithoutProjection,
        IsOptIn = c.IsOptIn,
        IsUserConfigurable = c.IsUserConfigurable,
        ConcurrencyToken = c.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public EarningType EarningType { get; set; }
    public ComponentValueType ValueType { get; set; }

    [ApiField(Label = "Formula Based Calculation Supported")]
    public bool IsFormulaBasedCalculationSupported { get; set; }

    public string[] FormulaBasedOn { get; set; } = [];
    public string CalculationFormula { get; set; } = string.Empty;

    [ApiField(Label = "Prorated")]
    public bool IsProRata { get; set; }

    [ApiField(Label = "Included in CTC")]
    public bool IsIncludedInCtc { get; set; }

    [ApiField(Label = "Included in Salary Structure")]
    public bool IsIncludedInSalaryStructure { get; set; }

    public ComponentStatus Status { get; set; }

    [ApiField(Label = "FBP Component")]
    public bool IsFbpComponent { get; set; }

    [ApiField(Label = "Variable Earning")]
    public bool IsVariable { get; set; }

    [ApiField(Label = "Included in EPF")]
    public bool IsIncludedInEpf { get; set; }

    public EpfInclusionType EpfInclusionType { get; set; }

    [ApiField(Label = "Included in ESI")]
    public bool IsIncludedInEsi { get; set; }

    [ApiField(Label = "Taxable")]
    public bool IsTaxable { get; set; }

    [ApiField(Label = "Show in Payslip")]
    public bool ShowInPayslip { get; set; }

    [ApiField(Label = "Calculate Tax Without Projection")]
    public bool CanCalculateTaxWithoutProjection { get; set; }

    [ApiField(Label = "Opt-in Component")]
    public bool IsOptIn { get; set; }

    [ApiField(Label = "User Configurable")]
    public bool IsUserConfigurable { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}