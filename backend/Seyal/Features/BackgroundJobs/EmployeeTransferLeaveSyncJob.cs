using Quartz;
using Seyal.Data;
using Seyal.Domain.Services;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class EmployeeTransferLeaveSyncJob(IServiceScopeFactory scopeFactory) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(context.MergedJobDataMap.GetString("BranchId"), out var branchId))
            return;

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var organizationId = await db.Branches.IgnoreQueryFilters().Where(b => b.Id == branchId && b.DeletedAt == null)
                                     .Select(b => (Guid?)b.OrganizationId).SingleOrDefaultAsync(cancellationToken);

        if (!organizationId.HasValue)
            return;

        db.CurrentOrganizationId = organizationId.Value;

        if (!await BranchOperationalAccess.IsAllowedAsync(db, organizationId.Value, branchId, cancellationToken))
            return;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<ILeavePolicySyncService>()
                   .ApplyScheduledTransfersAsync(branchId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}