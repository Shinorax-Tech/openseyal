using Quartz;
using Seyal.Data;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class MasterBranchDispatcherJob(IServiceScopeFactory scopeFactory,
                                       ILogger<MasterBranchDispatcherJob> logger,
                                       TimeProvider timeProvider)
    : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting MasterBranchDispatcherJob to evaluate branch timezones...");

        using var scope = scopeFactory.CreateScope();
        var catalogDb = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var branches = await catalogDb.Branches
                                      .IgnoreQueryFilters()
                                      .Where(b => b.DeletedAt == null && b.Organization.DeletedAt == null)
                                      .Include(b => b.Organization)
                                      .AsNoTracking()
                                      .ToListAsync(cancellationToken);

        var cronExecutions = await catalogDb.BranchCronExecutions
                                            .IgnoreQueryFilters()
                                            .AsNoTracking()
                                            .ToListAsync(cancellationToken);

        var cronExecutionMap = cronExecutions.ToDictionary(e => e.BranchId);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var branch in branches)
        {
            try
            {
                using var branchScope = scopeFactory.CreateScope();
                var db = branchScope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.CurrentOrganizationId = branch.OrganizationId;

                if (!await BranchOperationalAccess.IsAllowedAsync(
                         db,
                         branch.OrganizationId,
                         branch.Id,
                         cancellationToken))
                    continue;

                var tz = TimeZoneInfo.FindSystemTimeZoneById(branch.Timezone ?? branch.Organization.Timezone);
                var localTime = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
                var localDate = DateOnly.FromDateTime(localTime);

                cronExecutionMap.TryGetValue(branch.Id, out var execution);
                var lastRun = execution?.LastExecutedDate;

                if (lastRun == null || lastRun < localDate)
                {
                    logger.LogInformation(
                        "Triggering daily jobs for Branch {BranchId} (Local Date: {LocalDate}, Last Run: {LastRun})",
                        branch.Id,
                        localDate,
                        lastRun);

                    var jobData = new JobDataMap
                    {
                        { "BranchId", branch.Id.ToString() },
                        { "OrganizationId", branch.OrganizationId.ToString() }
                    };

                    await context.Scheduler.TriggerJob(
                        new(nameof(EmployeeTransferLeaveSyncJob)),
                        jobData,
                        cancellationToken);

                    await context.Scheduler.TriggerJob(
                        new(nameof(AbsentTimesheetGeneratorJob)),
                        jobData,
                        cancellationToken);

                    await context.Scheduler.TriggerJob(
                        new(nameof(ProductivityAggregationJob)),
                        jobData,
                        cancellationToken);

                    await context.Scheduler.TriggerJob(
                        new(nameof(EarnedLeaveBenefitJob)),
                        jobData,
                        cancellationToken);

                    if (localDate.Day == 1)
                    {
                        logger.LogInformation("Triggering monthly jobs for Branch {BranchId}", branch.Id);
                        await context.Scheduler.TriggerJob(
                            new(nameof(LeaveAccrualJob)),
                            jobData,
                            cancellationToken);
                        await context.Scheduler.TriggerJob(
                            new(nameof(ReimbursementRolloverJob)),
                            jobData,
                            cancellationToken);
                    }

                    if (execution == null)
                    {
                        execution = new()
                        {
                            BranchId = branch.Id,
                            OrganizationId = branch.OrganizationId,
                            LastExecutedDate = localDate
                        };
                        db.BranchCronExecutions.Add(execution);
                        cronExecutionMap[branch.Id] = execution;
                    }
                    else
                    {
                        execution.LastExecutedDate = localDate;
                        db.BranchCronExecutions.Update(execution);
                    }
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to dispatch jobs for branch {BranchId}", branch.Id);
            }
        }

        logger.LogInformation("MasterBranchDispatcherJob finished.");
    }
}