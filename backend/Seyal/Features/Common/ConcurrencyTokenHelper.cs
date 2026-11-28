namespace Seyal.Features.Common;

public static class ConcurrencyTokenHelper
{
    public static string ToHeader(uint xmin)
        => $"\"{xmin}\"";

    public static string ToHeader(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return "\"\"";

        return token.StartsWith('"') && token.EndsWith('"') ? token : $"\"{token}\"";
    }

    public static bool TryParseHeader(string header, out uint xmin)
    {
        var cleaned = header.Trim('"');

        return uint.TryParse(cleaned, out xmin);
    }
}