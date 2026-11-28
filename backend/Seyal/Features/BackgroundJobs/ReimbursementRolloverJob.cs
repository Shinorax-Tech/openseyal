using Quartz;
using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.BackgroundJobs;

[DisallowConcurrentExecution]
public class ReimbursementRolloverJob(IServiceScopeFactory scopeFactory,
                                      ILogger<ReimbursementRolloverJob> logger,
                                      TimeProvider timeProvider)
    : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting ReimbursementRolloverJob...");

        var branchIdStr = context.MergedJobDataMap.GetString("BranchId");

        if (string.IsNullOrEmpty(branchIdStr) || !Guid.TryParse(branchIdStr, out var branchId))
        {
            logger.LogWarning("No valid BranchId found in job data.");

            return;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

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

        var tz = TimeZoneInfo.FindSystemTimeZoneById(branch.Timezone ?? "UTC");
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, tz);

        var prevMonthTime = localNow.AddMonths(-1);
        var previousMonthRef = FiscalPeriod.FromMonth(prevMonthTime.Year, prevMonthTime.Month);
        var currentMonthRef = FiscalPeriod.FromMonth(localNow.Year, localNow.Month);

        var employees = await db.Employees
                                .Where(e => e.BranchId == branchId && e.Status == EmployeeStatus.Active)
                                .Select(e => e.Id)
                                .ToListAsync(cancellationToken);

        var recordsCreated = 0;

        foreach (var employeeId in employees)
        {
            var prevBalances = await db.Set<ReimbursementBalance>()
                                       .Include(b => b.ReimbursementComponent)
                                       .Where(b => b.EmployeeId == employeeId &&
                                                   b.FiscalPeriod.StartDate == previousMonthRef.StartDate &&
                                                   b.FiscalPeriod.EndDate == previousMonthRef.EndDate)
                                       .ToListAsync(cancellationToken);

            foreach (var prevBal in prevBalances)
            {
                var shouldRollover = prevBal.ReimbursementComponent.CarryForwardOption == CarryForwardOption.Monthly ||
                                     (prevBal.ReimbursementComponent.CarryForwardOption == CarryForwardOption.YearEnd &&
                                      localNow.Month != 4);

                if (shouldRollover)
                {
                    var newBalance = new ReimbursementBalance
                    {
                        OrganizationId = prevBal.OrganizationId,
                        EmployeeId = employeeId,
                        ReimbursementComponentId = prevBal.ReimbursementComponentId,
                        FiscalPeriod = currentMonthRef,
                        TotalAllotted = prevBal.ReimbursementComponent.MaxLimit + prevBal.AvailableBalance,
                        ClaimedSoFar = 0
                    };

                    db.Set<ReimbursementBalance>().Add(newBalance);
                    recordsCreated++;
                }
                else
                {
                    var newBalance = new ReimbursementBalance
                    {
                        OrganizationId = prevBal.OrganizationId,
                        EmployeeId = employeeId,
                        ReimbursementComponentId = prevBal.ReimbursementComponentId,
                        FiscalPeriod = currentMonthRef,
                        TotalAllotted = prevBal.ReimbursementComponent.MaxLimit,
                        ClaimedSoFar = 0
                    };

                    db.Set<ReimbursementBalance>().Add(newBalance);
                    recordsCreated++;
                }
            }
        }

        if (recordsCreated > 0)
            await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "ReimbursementRolloverJob finished for branch {BranchId}. Created {Count} rollover balances.",
            branchId,
            recordsCreated);
    }
}