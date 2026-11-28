using FluentValidation;

namespace Seyal.Features.CoreHR.Contacts;

public class ContactDto
{
    public DateTime? DeletedAt { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? AlternatePhone { get; set; }
    public string Email { get; set; } = string.Empty;
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpsertContactRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string Phone { get; set; } = string.Empty;
    public string? AlternatePhone { get; set; }
    public string Email { get; set; } = string.Empty;
}

public class UpsertContactValidator : Validator<UpsertContactRequest>
{
    public UpsertContactValidator()
    {
        RuleFor(x => x.Phone)
            .NotEmpty().WithMessage("Phone number is required.")
            .MaximumLength(50);

        RuleFor(x => x.AlternatePhone)
            .MaximumLength(50);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Invalid email format.")
            .MaximumLength(256);
    }
}