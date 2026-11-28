namespace Seyal.Data;

/// <summary>PostgreSQL timezone(text, timestamptz), yielding local wall time for date projections.</summary>
public static class ZonedDateSql
{
    public static DateTime LocalTime(string timezone, DateTimeOffset instant)
        => throw new InvalidOperationException("SQL function only.");
}