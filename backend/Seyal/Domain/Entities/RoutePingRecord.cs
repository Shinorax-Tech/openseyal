namespace Seyal.Domain.Entities;

public record RoutePingRecord
{
    public double Lng { get; init; }
    public double Lat { get; init; }
    public double? AccuracyMeters { get; init; }
    public DateTime RecordedAt { get; init; }
}