using FluentValidation;

namespace Seyal.Features.CoreHR.BankDetails;

public class BankDetailDto
{
    public DateTime? DeletedAt { get; set; }
    public string BankName { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string BankRoutingCode { get; set; } = string.Empty;
    public string NationalTaxId { get; set; } = string.Empty;
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpsertBankDetailRequest
{
    public Guid Id { get; set; } // EmployeeId

    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string BankName { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string BankRoutingCode { get; set; } = string.Empty;
    public string NationalTaxId { get; set; } = string.Empty;
}

public class UpsertBankDetailValidator : Validator<UpsertBankDetailRequest>
{
    public UpsertBankDetailValidator()
    {
        RuleFor(x => x.BankName)
            .NotEmpty().WithMessage("Bank name is required.")
            .MaximumLength(256);

        RuleFor(x => x.AccountNumber)
            .NotEmpty().WithMessage("Account number is required.")
            .MaximumLength(50);

        RuleFor(x => x.BankRoutingCode)
            .NotEmpty().WithMessage("Routing code is required.")
            .MaximumLength(50);

        RuleFor(x => x.NationalTaxId)
            .NotEmpty().WithMessage("National Tax ID is required.")
            .MaximumLength(50);
    }
}