namespace Seyal.Domain.Entities;

public record IdlePeriodRecord
{
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
}