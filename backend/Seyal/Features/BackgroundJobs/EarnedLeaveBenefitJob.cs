using Quartz;
using Seyal.Data;
using Seyal.Domain.Services;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public sealed class EarnedLeaveBenefitJob(IServiceScopeFactory scopeFactory) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(context.MergedJobDataMap.GetString("BranchId"), out var branchId) ||
            !Guid.TryParse(context.MergedJobDataMap.GetString("OrganizationId"), out var organizationId))
            return;

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId;

        if (!await db.Branches.AnyAsync(b => b.Id == branchId, cancellationToken) ||
            !await BranchOperationalAccess.IsAllowedAsync(db, organizationId, branchId, cancellationToken))
            return;

        var today = await scope.ServiceProvider.GetRequiredService<IEmployeeAssignmentService>()
                               .TodayAsync(organizationId, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<EarnedLeaveBenefitReconciler>()
                   .ReconcileBranchAsync(branchId, today, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<StatutoryEarnedLeaveReconciler>()
                   .ReconcileBranchAsync(branchId, today.AddDays(-1), cancellationToken);
        await scope.ServiceProvider.GetRequiredService<OshLeaveRolloverService>()
                   .ReconcileBranchAsync(branchId, today, cancellationToken);
    }
}