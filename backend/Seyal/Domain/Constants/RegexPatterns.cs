namespace Seyal.Domain.Constants;

public static class RegexPatterns
{
    public const string IfscCode = @"^[A-Z]{4}0[A-Z0-9]{6}$";
    public const string PanNumber = @"^[A-Z]{5}[0-9]{4}[A-Z]$";
    public const string TanNumber = @"^[A-Z]{4}[0-9]{5}[A-Z]$";
}