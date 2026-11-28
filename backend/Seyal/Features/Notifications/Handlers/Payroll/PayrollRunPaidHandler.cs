using Seyal.Data;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Jobs;

namespace Seyal.Features.Notifications.Handlers.Payroll;

public class PayrollRunPaidHandler(AppDbContext dbContext,
                                   ILogger<PayrollRunPaidHandler> logger) : IEventHandler<PayrollRunPaidEvent>
{
    public async Task HandleAsync(PayrollRunPaidEvent ev, CancellationToken ct)
    {
        try
        {
            dbContext.CurrentOrganizationId = ev.OrganizationId;

            // Fetch all payslip metadata for this payroll run
            // We only need the IDs, we don't need the heavy line items or relationships
            var payslips = await dbContext.PaySlips
                                          .Where(p => p.PayrollRunId == ev.PayrollRunId &&
                                                      p.OrganizationId == ev.OrganizationId)
                                          .Select(p => new { p.Id, p.EmployeeId })
                                          .AsNoTracking()
                                          .ToListAsync(ct);

            if (payslips.Count == 0)
                return;

            // Fire-and-forget: Queue all the processing commands into Redis
            foreach (var slip in payslips)
            {
                await new ProcessPayslipNotificationCommand
                {
                    OrganizationId = ev.OrganizationId,
                    EmployeeId = slip.EmployeeId,
                    PayslipId = slip.Id,
                    PayPeriodStart = ev.PayPeriodStart,
                    PayPeriodEnd = ev.PayPeriodEnd
                }.QueueJobAsync(ct: ct);
            }

            logger.LogInformation(
                "Successfully queued {Count} ProcessPayslipNotificationCommands for PayrollRun {RunId}",
                payslips.Count,
                ev.PayrollRunId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fan-out payslip notifications for PayrollRun {RunId}", ev.PayrollRunId);
        }
    }
}