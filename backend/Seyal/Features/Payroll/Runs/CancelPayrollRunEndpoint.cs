using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class CancelPayrollRunRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class CancelPayrollRunEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser,
                                      OrganizationLeaveEncashment organizationLeaveEncashment)
    : Endpoint<CancelPayrollRunRequest, PayrollRunResponse>
{
    public override void Configure()
    {
        Post("{id}/cancel");
        Group<PayrollRunGroup>();
        Definition.RequirePermission(AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(CancelPayrollRunRequest req, CancellationToken ct)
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

        if (run.Status == PayrollRunStatus.Paid)
        {
            throw new ApiException(
                409,
                "Cannot cancel a payroll run that has already been marked as Paid. This requires manual voids or ledger adjustments.");
        }

        if (run.Status == PayrollRunStatus.Cancelled)
            throw new ApiException(409, "This payroll run is already cancelled.");

        dbContext.RequireVersion(run, req.IfMatch);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await organizationLeaveEncashment.ApplyRunTransitionAsync(run.PaySlips, false, ct);

        // Update Run Status
        run.Status = PayrollRunStatus.Cancelled;

        // Cascade Status Update to all PaySlips
        foreach (var slip in run.PaySlips)
            slip.Status = PayslipStatus.Cancelled;

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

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