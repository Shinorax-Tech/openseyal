using Seyal.Domain.Entities;

namespace Seyal.Features.Attendance.Productivity.Services;

public interface IProductivityTelemetryService
{
    Task TrackAppUsageAsync(Guid employeeId, DateOnly date, Dictionary<string, int> appUsageBatch);
    Task TrackIdlePeriodsAsync(Guid employeeId, DateOnly date, List<IdlePeriodRecord> idlePeriods);

    Task<(Dictionary<string, int> AppUsage, List<IdlePeriodRecord> IdlePeriods)> GetAndClearDailyTelemetryAsync(
        Guid employeeId,
        DateOnly date);
}