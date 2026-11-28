using Quartz;
using Seyal.Data;
using Seyal.Domain.Services;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class LeaveAccrualJob(IServiceScopeFactory scopeFactory,
                             ILogger<LeaveAccrualJob> logger,
                             TimeProvider timeProvider) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(context.MergedJobDataMap.GetString("BranchId"), out var branchId))
            return;

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var branch = await db.Branches.IgnoreQueryFilters().AsNoTracking().Include(b => b.Organization)
                             .FirstOrDefaultAsync(
                                 b => b.Id == branchId && b.DeletedAt == null && b.Organization.DeletedAt == null,
                                 cancellationToken);

        if (branch == null)
            return;

        db.CurrentOrganizationId = branch.OrganizationId;

        if (!await BranchOperationalAccess.IsAllowedAsync(db, branch.OrganizationId, branchId, cancellationToken))
            return;

        var timezone = TimeZoneInfo.FindSystemTimeZoneById(branch.Timezone ?? branch.Organization.Timezone);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timezone).DateTime);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var service = scope.ServiceProvider.GetRequiredService<ILeavePolicySyncService>();

        // Scheduled transfers must clamp before the new period is credited.
        await service.ApplyScheduledTransfersAsync(branchId, cancellationToken);
        await service.AccrueAsync(branchId, date, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Leave accrual completed for branch {BranchId} on {Date}.", branchId, date);
    }
}