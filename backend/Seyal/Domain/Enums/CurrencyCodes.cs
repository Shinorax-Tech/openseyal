namespace Seyal.Domain.Enums;

/// <summary>Validates currency codes received at payment-provider boundaries.</summary>
public static class CurrencyCodes
{
    public static CurrencyCode Parse(string? code)
    {
        if (code is { Length: 3 } &&
            Enum.TryParse<CurrencyCode>(code, out var currency) &&
            Enum.IsDefined(currency) &&
            currency.ToString() == code)
            return currency;

        throw new ArgumentException($"Unknown ISO currency code '{code}'.", nameof(code));
    }
}