using FluentValidation;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Statutory.Esi;

[ApiResource("EsiConfigurations")]
public class EsiResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string RegistrationNumber { get; set; } = string.Empty;
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public decimal EmployeeContributionRate { get; set; }
    public decimal EmployerContributionRate { get; set; }

    [ApiField(Label = "Included in CTC")]
    public bool IsIncludedInCtc { get; set; }

    [ApiField(Label = "Included in Salary Structure")]
    public bool IsIncludedInSalaryStructure { get; set; }

    [ApiField(Label = "Employer ESI Included in CTC")]
    public bool CanEnableEmployerEsiInCtc { get; set; }

    [ApiField(Label = "Active")]
    public bool IsActive { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpsertEsiRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string RegistrationNumber { get; set; } = string.Empty;
    public StatutoryDeductionCycle DeductionCycle { get; set; }
    public decimal EmployeeContributionRate { get; set; }
    public decimal EmployerContributionRate { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public bool CanEnableEmployerEsiInCtc { get; set; }
    public bool IsActive { get; set; }
}

public class UpsertEsiValidator : Validator<UpsertEsiRequest>
{
    public UpsertEsiValidator()
    {
        RuleFor(x => x.RegistrationNumber).MaximumLength(50);
        RuleFor(x => x.DeductionCycle).IsInEnum();
        RuleFor(x => x.EmployeeContributionRate).InclusiveBetween(0, 100);
        RuleFor(x => x.EmployerContributionRate).InclusiveBetween(0, 100);
    }
}