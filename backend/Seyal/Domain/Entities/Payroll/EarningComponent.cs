using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class EarningComponent : BaseEntity, ICanSoftDelete
{
    public string DisplayName { get; set; } = string.Empty;
    public EarningType EarningType { get; set; }
    public ComponentValueType ValueType { get; set; }
    public bool IsFormulaBasedCalculationSupported { get; set; }
    public string[] FormulaBasedOn { get; set; } = [];
    public string CalculationFormula { get; set; } = string.Empty;
    public bool IsProRata { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
    public bool IsFbpComponent { get; set; }
    public bool IsVariable { get; set; }
    public bool IsIncludedInEpf { get; set; }
    public EpfInclusionType EpfInclusionType { get; set; }
    public bool IsIncludedInEsi { get; set; }
    public bool IsTaxable { get; set; }
    public bool ShowInPayslip { get; set; }
    public bool CanCalculateTaxWithoutProjection { get; set; }
    public bool IsOptIn { get; set; }
    public bool IsUserConfigurable { get; set; }
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}