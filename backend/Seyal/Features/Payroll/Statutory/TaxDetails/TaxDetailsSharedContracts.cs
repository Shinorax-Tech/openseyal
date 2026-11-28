using FluentValidation;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Statutory.TaxDetails;

[ApiResource("OrganisationTaxDetails")]
public class TaxDetailsResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string PanNumber { get; set; } = string.Empty;
    public string TanNumber { get; set; } = string.Empty;
    public string TdsCircle { get; set; } = string.Empty;
    public StatutoryDeductionCycle TaxPaymentFrequency { get; set; }
    public TaxDeductorType DeductorType { get; set; }
    public string AuthorizedPersonName { get; set; } = string.Empty;
    public string AuthorizedPersonFatherName { get; set; } = string.Empty;
    public string AuthorizedPersonDesignation { get; set; } = string.Empty;

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpsertTaxDetailsRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string PanNumber { get; set; } = string.Empty;
    public string TanNumber { get; set; } = string.Empty;
    public string TdsCircle { get; set; } = string.Empty;
    public StatutoryDeductionCycle TaxPaymentFrequency { get; set; }
    public TaxDeductorType DeductorType { get; set; }
    public string AuthorizedPersonName { get; set; } = string.Empty;
    public string AuthorizedPersonFatherName { get; set; } = string.Empty;
    public string AuthorizedPersonDesignation { get; set; } = string.Empty;
}

public class UpsertTaxDetailsValidator : Validator<UpsertTaxDetailsRequest>
{
    public UpsertTaxDetailsValidator()
    {
        RuleFor(x => x.PanNumber)
            .Matches(RegexPatterns.PanNumber).WithMessage("Invalid PAN format.")
            .When(x => !string.IsNullOrWhiteSpace(x.PanNumber));

        RuleFor(x => x.TanNumber)
            .Matches(RegexPatterns.TanNumber).WithMessage("Invalid TAN format.")
            .When(x => !string.IsNullOrWhiteSpace(x.TanNumber));

        RuleFor(x => x.TdsCircle).MaximumLength(256);
        RuleFor(x => x.TaxPaymentFrequency).IsInEnum();
        RuleFor(x => x.DeductorType).IsInEnum();
        RuleFor(x => x.AuthorizedPersonName).MaximumLength(256);
        RuleFor(x => x.AuthorizedPersonFatherName).MaximumLength(256);
        RuleFor(x => x.AuthorizedPersonDesignation).MaximumLength(256);
    }
}