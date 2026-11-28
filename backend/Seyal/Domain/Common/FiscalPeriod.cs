using System.ComponentModel.DataAnnotations.Schema;

namespace Seyal.Domain.Common;

[ComplexType]
public record FiscalPeriod(DateOnly StartDate, DateOnly EndDate)
{
    public FiscalPeriod() : this(DateOnly.MinValue, DateOnly.MinValue) { }

    public static FiscalPeriod FromIndianFiscalYear(int startYear)
        => new(new(startYear, 4, 1), new(startYear + 1, 3, 31));

    public static FiscalPeriod FromMonth(int year, int month)
    {
        var startDate = new DateOnly(year, month, 1);
        var endDate = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        return new(startDate, endDate);
    }

    public static FiscalPeriod CurrentIndianFiscalYear(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var startYear = now.Month >= 4 ? now.Year : now.Year - 1;

        return FromIndianFiscalYear(startYear);
    }

    public static FiscalPeriod ParseIndianFiscalYear(string fiscalYear)
    {
        // Example: "2024-2025" or "2024-25" or "FY24-25"
        if (string.IsNullOrWhiteSpace(fiscalYear))
            throw new ArgumentException("Fiscal year cannot be null or empty.");

        var cleaned = fiscalYear.Replace("FY", "", StringComparison.OrdinalIgnoreCase).Trim();
        var parts = cleaned.Split('-');

        if (parts.Length > 0 && int.TryParse(parts[0], out var startYear))
        {
            if (startYear < 100)
                startYear += 2000;

            return FromIndianFiscalYear(startYear);
        }

        throw new ArgumentException($"Invalid fiscal year format: {fiscalYear}");
    }
}