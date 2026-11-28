using Quartz;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class StaleSessionMonitorJob(IServiceScopeFactory scopeFactory,
                                    ILogger<StaleSessionMonitorJob> logger,
                                    TimeProvider timeProvider) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting StaleSessionMonitorJob...");

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var telemetryService = scope.ServiceProvider.GetRequiredService<ILocationTelemetryService>();
        var timesheetSync = scope.ServiceProvider.GetRequiredService<IAttendanceTimesheetSyncService>();

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var openSessions = await db.AttendanceSessions
                                   .IgnoreQueryFilters(["Organization"])
                                   .Include(s => s.Employee).ThenInclude(e => e.Shift)
                                   .Include(s => s.Employee).ThenInclude(e => e.WorkWeekProfile)
                                   .Include(s => s.Employee).ThenInclude(e => e.Branch)
                                   .ThenInclude(b => b!.WorkWeekProfile)
                                   .Where(s => s.CheckOut == null)
                                   .ToListAsync(cancellationToken);

        if (openSessions.Count == 0)
            return;

        var organizationIds = openSessions.Select(s => s.OrganizationId).Distinct().ToList();
        var policies = await db.AttendancePolicies
                               .IgnoreQueryFilters(["Organization"])
                               .Where(p => organizationIds.Contains(p.OrganizationId) &&
                                           p.TrackingMode == LocationTrackingMode.Continuous &&
                                           p.AutoCheckoutOnMissingPings)
                               .ToListAsync(cancellationToken);

        var autoClockOutCount = 0;

        foreach (var session in openSessions)
        {
            db.CurrentOrganizationId = session.OrganizationId;
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>()
                       .LockAsync(session.OrganizationId, session.EmployeeId, cancellationToken);
            await db.Entry(session).ReloadAsync(cancellationToken);

            if (session.CheckOut != null || session.DeletedAt != null)
                continue;

            if (!await BranchOperationalAccess.IsAllowedAsync(
                     db,
                     session.OrganizationId,
                     session.BranchId,
                     cancellationToken))
                continue;

            var policy = policies
                         .Where(p => p.OrganizationId == session.OrganizationId &&
                                     (p.BranchId == session.BranchId || p.BranchId == null))
                         .OrderByDescending(p => p.BranchId != null)
                         .FirstOrDefault();

            if (policy is not { LocationPingIntervalMinutes: not null })
                continue;

            var thresholdTicks = nowUtc.AddMinutes(-(policy.LocationPingIntervalMinutes.Value * 2)).Ticks;
            var lastPingTicks = await telemetryService.GetLastPingTicksAsync(session.Id) ?? session.CheckIn.Ticks;

            if (lastPingTicks < thresholdTicks)
            {
                var pings = await telemetryService.GetAndClearSessionPingsAsync(session.Id);
                DateTime actualCheckoutTime;

                if (pings.Count > 0)
                {
                    actualCheckoutTime = pings.Max(p => p.RecordedAt);
                    session.RoutePings.AddRange(pings);
                    session.RoutePings = [.. session.RoutePings.OrderBy(p => p.RecordedAt)];

                    var lastPing = pings.OrderByDescending(p => p.RecordedAt).First();
                    session.CheckOutLocation = new(lastPing.Lng, lastPing.Lat) { SRID = 4326 };
                }
                else
                    actualCheckoutTime = new(lastPingTicks, DateTimeKind.Utc);

                session.CheckOut = actualCheckoutTime;
                session.TotalMinutes = (int)(actualCheckoutTime - session.CheckIn).TotalMinutes;

                await timesheetSync.RecalculateDailyTimesheetAsync(
                    session.OrganizationId,
                    session.EmployeeId,
                    session.Date,
                    cancellationToken);

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await telemetryService.RemoveActiveSessionAsync(session.Id);
                await new SessionAutoClockedOutEvent
                {
                    OrganizationId = session.OrganizationId,
                    BranchId = session.BranchId,
                    EmployeeId = session.EmployeeId,
                    SessionId = session.Id,
                    Date = session.Date,
                    CheckOut = session.CheckOut.Value
                }.PublishAsync(Mode.WaitForNone, cancellationToken);

                autoClockOutCount++;
            }
        }

        if (autoClockOutCount > 0)
        {
            logger.LogInformation(
                "StaleSessionMonitorJob auto-clocked out {Count} abandoned sessions.",
                autoClockOutCount);
        }
    }
}