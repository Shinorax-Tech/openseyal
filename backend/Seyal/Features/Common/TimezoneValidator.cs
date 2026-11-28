namespace Seyal.Features.Common;

public static class TimezoneValidator
{
    public static bool IsValid(string? timezoneId)
    {
        if (string.IsNullOrWhiteSpace(timezoneId))
            return true; // Optional fields shouldn't fail validation if empty

        try
        {
            return TimeZoneInfo.TryFindSystemTimeZoneById(timezoneId, out _);
        }
        catch (Exception)
        {
            return false;
        }
    }
}