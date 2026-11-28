using Quartz;
using Seyal.Data;
using Seyal.Features.Attendance.Sessions.Services;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class HourlyRouteSyncJob(IServiceScopeFactory scopeFactory, ILogger<HourlyRouteSyncJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting HourlyRouteSyncJob to flush location telemetry...");

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var telemetryService = scope.ServiceProvider.GetRequiredService<ILocationTelemetryService>();

        var sessionIds = await telemetryService.GetAllTrackedSessionIdsAsync();

        if (sessionIds.Count == 0)
            return;

        var chunks = sessionIds.Chunk(100);

        foreach (var chunk in chunks)
        {
            var chunkList = chunk.ToList();

            var sessions = await db.AttendanceSessions
                                   .IgnoreQueryFilters()
                                   .Where(s => chunkList.Contains(s.Id))
                                   .ToListAsync(cancellationToken);

            foreach (var organizationSessions in sessions.GroupBy(s => s.OrganizationId))
            {
                db.CurrentOrganizationId = organizationSessions.Key;

                foreach (var session in organizationSessions)
                {
                    if (!await BranchOperationalAccess.IsAllowedAsync(
                             db,
                             session.OrganizationId,
                             session.BranchId,
                             cancellationToken))
                        continue;

                    var pings = await telemetryService.GetAndClearSessionPingsAsync(session.Id);

                    if (pings.Count <= 0)
                        continue;

                    session.RoutePings.AddRange(pings);
                    session.RoutePings = [.. session.RoutePings.OrderBy(p => p.RecordedAt)];
                }

                await db.SaveChangesAsync(cancellationToken);
            }
        }

        logger.LogInformation("Flushed location pings for {Count} active sessions.", sessionIds.Count);
    }
}