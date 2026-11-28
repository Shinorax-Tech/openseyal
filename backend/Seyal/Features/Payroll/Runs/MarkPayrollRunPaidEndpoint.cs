using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class MarkPayrollRunPaidRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class MarkPayrollRunPaidEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser)
    : Endpoint<MarkPayrollRunPaidRequest, PayrollRunResponse>
{
    public override void Configure()
    {
        Post("{id}/mark-paid");
        Group<PayrollRunGroup>();
        Definition.RequirePermission(AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(MarkPayrollRunPaidRequest req, CancellationToken ct)
    {
        var run = await dbContext.PayrollRuns.AuthorizeScope(
                                     currentUser,
                                     AppPermissions.PayrollRun)
                                 .Include(r => r.PaySlips).Include(r => r.Branch)
                                 .FirstOrDefaultAsync(r => r.Id == req.Id, ct);

        if (run == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (run.Status != PayrollRunStatus.Generated)
        {
            throw new ApiException(
                409,
                $"Cannot mark as paid. The run is currently {run.Status}. It must be Generated first.");
        }

        dbContext.RequireVersion(run, req.IfMatch);

        await using var settlementTransaction = await dbContext.Database.BeginTransactionAsync(ct);
        foreach (var employeeId in run.PaySlips.Select(p => p.EmployeeId).Distinct().Order())
            await ResignationIntegrity.LockEmployeeAsync(dbContext, currentUser.OrganizationId!.Value, employeeId, ct);
        dbContext.SettlementPaymentMutation = true;

        if (run.PayrollType == PayrollRunType.FullAndFinalSettlement)
        {
            foreach (var slip in run.PaySlips.Where(p => p.EmployeeSeparationId.HasValue))
            {
                var separation = await dbContext.EmployeeSeparations.SingleOrDefaultAsync(
                                     s => s.Id == slip.EmployeeSeparationId && s.EmployeeId == slip.EmployeeId,
                                     ct);

                if (separation == null || separation.SettlementDone)
                    throw new ApiException(409, "The linked separation is unavailable or already settled.");

                separation.SettlementDone = true;
                separation.SettlementDate = run.PayDate;
            }
        }

        // Update Run Status
        run.Status = PayrollRunStatus.Paid;

        // Cascade Status Update to all PaySlips
        foreach (var slip in run.PaySlips)
            slip.Status = PayslipStatus.Paid;

        await dbContext.SaveChangesAsync(ct);
        await settlementTransaction.CommitAsync(ct);

        await new PayrollRunPaidEvent
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            PayrollRunId = run.Id,
            BranchId = run.BranchId,
            PayPeriodStart = run.PayPeriodStart,
            PayPeriodEnd = run.PayPeriodEnd,
            PayDate = run.PayDate
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        await Send.OkAsync(
            new()
            {
                Id = run.Id,
                BranchId = run.BranchId, PayPeriodStart = run.PayPeriodStart, PayPeriodEnd = run.PayPeriodEnd,
                BranchName = run.Branch.Name,
                Currency = run.Branch.Currency ?? CurrencyCode.XXX,
                Status = run.Status, TotalEmployeesProcessed = run.PaySlips.Count,
                TotalGrossPay = run.PaySlips.Sum(p => p.GrossPay),
                TotalDeductions = run.PaySlips.Sum(p => p.TotalDeductions),
                TotalNetPay = run.PaySlips.Sum(p => p.NetPay), CreatedAt = run.CreatedAt,
                PayScheduleId = run.PayScheduleId,
                ConcurrencyToken = run.xmin.ToString()
            },
            ct);
    }
}