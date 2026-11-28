using Quartz;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Productivity.Services;
using Seyal.Features.Common.Services;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class ProductivityAggregationJob(IServiceScopeFactory scopeFactory,
                                        ILogger<ProductivityAggregationJob> logger,
                                        TimeProvider timeProvider) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var branchIdStr = context.MergedJobDataMap.GetString("BranchId");
        var organizationIdStr = context.MergedJobDataMap.GetString("OrganizationId");

        if (!Guid.TryParse(branchIdStr, out var branchId) || !Guid.TryParse(organizationIdStr, out var organizationId))
        {
            logger.LogError("Invalid BranchId or OrganizationId in JobDataMap");

            return;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId;

        if (!await BranchOperationalAccess.IsAllowedAsync(db, organizationId, branchId, cancellationToken))
            return;

        var telemetryService = scope.ServiceProvider.GetRequiredService<IProductivityTelemetryService>();
        var timezoneService = scope.ServiceProvider.GetRequiredService<ITimezoneService>();

        var tzInfo = await timezoneService.GetEffectiveTimezoneAsync(organizationId, branchId, cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var localTime = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tzInfo);

        var yesterdayDate = DateOnly.FromDateTime(localTime).AddDays(-1);

        logger.LogInformation(
            "Starting ProductivityAggregationJob for Branch {BranchId} for Date {Date}",
            branchId,
            yesterdayDate);

        var activeEmployees = await db.Employees
                                      .IgnoreQueryFilters()
                                      .Where(e => e.Assignments.Any(a
                                                      => a.BranchId == branchId &&
                                                         a.CancelledAt == null &&
                                                         a.EffectiveFrom <= yesterdayDate &&
                                                         (a.EffectiveTo == null || yesterdayDate < a.EffectiveTo)) &&
                                                  e.OrganizationId == organizationId &&
                                                  e.JoinedAt <= yesterdayDate &&
                                                  (e.ExitDate == null || e.ExitDate >= yesterdayDate))
                                      .Select(e => e.Id)
                                      .ToListAsync(cancellationToken);

        var logsToSave = new List<DailyProductivityLog>();

        foreach (var employeeId in activeEmployees)
        {
            try
            {
                var (appUsage, idlePeriods) =
                    await telemetryService.GetAndClearDailyTelemetryAsync(employeeId, yesterdayDate);

                if (appUsage.Count == 0 && idlePeriods.Count == 0)
                    continue;

                var totalTrackedSeconds = appUsage.Values.Sum();
                var totalIdleSeconds = idlePeriods.Sum(p => (int)(p.End - p.Start).TotalSeconds);

                var log = new DailyProductivityLog
                {
                    OrganizationId = organizationId,
                    EmployeeId = employeeId,
                    Date = yesterdayDate,
                    TotalTrackedSeconds = totalTrackedSeconds,
                    TotalIdleSeconds = totalIdleSeconds,
                    AppUsage = appUsage,
                    IdlePeriods = idlePeriods
                };

                logsToSave.Add(log);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Error aggregating productivity for Employee {EmployeeId} on {Date}",
                    employeeId,
                    yesterdayDate);
            }
        }

        if (logsToSave.Count > 0)
        {
            db.CurrentOrganizationId = organizationId;

            db.DailyProductivityLogs.AddRange(logsToSave);
            await db.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Saved {Count} productivity logs for Branch {BranchId}", logsToSave.Count, branchId);
        }
    }
}