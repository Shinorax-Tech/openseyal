using FluentValidation;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Statutory.ProfessionalTax;

public class ProfessionalTaxSlabDto
{
    public DateTime? DeletedAt { get; set; }
    public decimal StartAmount { get; set; }
    public decimal EndAmount { get; set; }
    public decimal PayAmount { get; set; }
    public bool IsFemaleExempted { get; set; }
    public string[] DeductionMonths { get; set; } = [];
}

[ApiResource("ProfessionalTaxConfigurations")]
public class ProfessionalTaxResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;

    [ApiField(Label = "PT Number")]
    public string PtNumber { get; set; } = string.Empty;

    [ApiField(Label = "Professional Tax Supported")]
    public bool IsProfessionalTaxSupported { get; set; }

    public StatutoryDeductionCycle TaxConfigurationFrequency { get; set; }
    public StatutoryDeductionCycle GrossSalaryConfigurationFrequency { get; set; }
    public List<ProfessionalTaxSlabDto> Slabs { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class CreateProfessionalTaxRequest : IProfessionalTaxInput
{
    public string LocationName { get; set; } = string.Empty;
    public string PtNumber { get; set; } = string.Empty;
    public bool IsProfessionalTaxSupported { get; set; }
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public StatutoryDeductionCycle TaxConfigurationFrequency { get; set; }
    public StatutoryDeductionCycle GrossSalaryConfigurationFrequency { get; set; }
    public List<ProfessionalTaxSlabDto> Slabs { get; set; } = [];
}

public class UpdateProfessionalTaxRequest : IProfessionalTaxInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string LocationName { get; set; } = string.Empty;
    public string PtNumber { get; set; } = string.Empty;
    public bool IsProfessionalTaxSupported { get; set; }
    public string State { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public StatutoryDeductionCycle TaxConfigurationFrequency { get; set; }
    public StatutoryDeductionCycle GrossSalaryConfigurationFrequency { get; set; }
    public List<ProfessionalTaxSlabDto> Slabs { get; set; } = [];
}

public class ProfessionalTaxSlabValidator : Validator<ProfessionalTaxSlabDto>
{
    public ProfessionalTaxSlabValidator()
    {
        RuleFor(x => x.StartAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EndAmount).GreaterThanOrEqualTo(x => x.StartAmount)
                                 .WithMessage("EndAmount must be greater than or equal to StartAmount.");
        RuleFor(x => x.PayAmount).GreaterThanOrEqualTo(0);
    }
}

public class CreateProfessionalTaxValidator : Validator<CreateProfessionalTaxRequest>
{
    public CreateProfessionalTaxValidator()
    {
        Include(new ProfessionalTaxRules<CreateProfessionalTaxRequest>());
    }
}

public class UpdateProfessionalTaxValidator : Validator<UpdateProfessionalTaxRequest>
{
    public UpdateProfessionalTaxValidator()
    {
        Include(new ProfessionalTaxRules<UpdateProfessionalTaxRequest>());
    }
}

internal interface IProfessionalTaxInput
{
    string State { get; }
    string StateCode { get; }
    StatutoryDeductionCycle TaxConfigurationFrequency { get; }
    StatutoryDeductionCycle GrossSalaryConfigurationFrequency { get; }
    List<ProfessionalTaxSlabDto> Slabs { get; }
}

internal sealed class ProfessionalTaxRules<T> : AbstractValidator<T> where T : IProfessionalTaxInput
{
    public ProfessionalTaxRules()
    {
        RuleFor(x => x.State).NotEmpty().MaximumLength(100);
        RuleFor(x => x.StateCode).NotEmpty().MaximumLength(10);
        RuleFor(x => x.TaxConfigurationFrequency).IsInEnum();
        RuleFor(x => x.GrossSalaryConfigurationFrequency).IsInEnum();
        RuleForEach(x => x.Slabs).SetValidator(new ProfessionalTaxSlabValidator());
    }
}