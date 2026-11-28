using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class FinalizePayrollRunRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class FinalizePayrollRunEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        OrganizationLeaveEncashment organizationLeaveEncashment,
                                        IEmployeeAssignmentService assignments)
    : Endpoint<FinalizePayrollRunRequest, PayrollRunResponse>
{
    public override void Configure()
    {
        Post("{id}/finalize");
        Group<PayrollRunGroup>();
        Definition.RequirePermission(AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(FinalizePayrollRunRequest req, CancellationToken ct)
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

        if (run.Status != PayrollRunStatus.Draft)
        {
            throw new ApiException(
                409,
                $"Cannot finalize a payroll run that is currently {run.Status}. It must be in Draft status.");
        }

        dbContext.RequireVersion(run, req.IfMatch);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        foreach (var employeeId in run.PaySlips.Select(p => p.EmployeeId).Distinct().Order())
            await assignments.LockAsync(run.OrganizationId, employeeId, ct);

        await organizationLeaveEncashment.ApplyRunTransitionAsync(run.PaySlips, true, ct);

        // Update Run Status
        run.Status = PayrollRunStatus.Generated;

        // Cascade Status Update to all PaySlips
        foreach (var slip in run.PaySlips)
            slip.Status = PayslipStatus.Generated;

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