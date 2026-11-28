using Quartz;
using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Features.Common.Services;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class AbsentTimesheetGeneratorJob(IServiceScopeFactory scopeFactory,
                                         ILogger<AbsentTimesheetGeneratorJob> logger,
                                         TimeProvider timeProvider)
    : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting AbsentTimesheetGeneratorJob...");

        var branchIdStr = context.MergedJobDataMap.GetString("BranchId");

        if (string.IsNullOrEmpty(branchIdStr) || !Guid.TryParse(branchIdStr, out var branchId))
        {
            logger.LogWarning("No valid BranchId found in job data.");

            return;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var timesheetSync = scope.ServiceProvider.GetRequiredService<IAttendanceTimesheetSyncService>();
        var tzService = scope.ServiceProvider.GetRequiredService<ITimezoneService>();

        var branch = await db.Branches.AsNoTracking()
                             .IgnoreQueryFilters()
                             .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);

        if (branch == null)
        {
            logger.LogWarning("Branch {BranchId} not found.", branchId);

            return;
        }

        db.CurrentOrganizationId = branch.OrganizationId;

        if (!await BranchOperationalAccess.IsAllowedAsync(db, branch.OrganizationId, branchId, cancellationToken))
            return;

        var tz = await tzService.GetEffectiveTimezoneAsync(branch.OrganizationId, branchId, cancellationToken);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, tz);
        var yesterdayDate = DateOnly.FromDateTime(localNow.AddDays(-1));

        var employees = await db.Employees
                                .Include(e => e.WorkWeekProfile)
                                .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                                .Include(e => e.Shift)
                                .Where(e => e.Assignments.Any(a
                                                => a.BranchId == branchId &&
                                                   a.CancelledAt == null &&
                                                   a.EffectiveFrom <= yesterdayDate &&
                                                   (a.EffectiveTo == null || yesterdayDate < a.EffectiveTo)) &&
                                            e.JoinedAt <= yesterdayDate &&
                                            (e.ExitDate == null || e.ExitDate >= yesterdayDate))
                                .ToListAsync(cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var generatedCount = 0;

        foreach (var employee in employees.OrderBy(e => e.Id))
        {
            await scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>()
                       .LockAsync(branch.OrganizationId, employee.Id, cancellationToken);
            employee.AssignmentDateOverride = yesterdayDate;
            var hasTimesheet = await db.TimeSheets
                                       .AnyAsync(
                                           t => t.EmployeeId == employee.Id && t.Date == yesterdayDate,
                                           cancellationToken);

            if (!hasTimesheet)
            {
                await timesheetSync.RecalculateDailyTimesheetAsync(
                    branch.OrganizationId,
                    employee.Id,
                    yesterdayDate,
                    cancellationToken);
                generatedCount++;
            }
        }

        if (generatedCount > 0)
            await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "AbsentTimesheetGeneratorJob finished for branch {BranchId}. Generated {Count} absent records.",
            branchId,
            generatedCount);
    }
}