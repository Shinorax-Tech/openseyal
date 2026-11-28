using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class DeletePayrollRunRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeletePayrollRunEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser,
                                      OrganizationLeaveEncashment organizationLeaveEncashment)
    : Endpoint<DeletePayrollRunRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<PayrollRunGroup>();
        Definition.RequirePermission(AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(DeletePayrollRunRequest req, CancellationToken ct)
    {
        var run = await dbContext.PayrollRuns.AuthorizeScope(
                                     currentUser,
                                     AppPermissions.PayrollRun)
                                 .Include(r => r.PaySlips)
                                 .ThenInclude(p => p.LineItems)
                                 .FirstOrDefaultAsync(r => r.Id == req.Id, ct);

        if (run == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(run, req.IfMatch);

        // Business Rule: Only Draft or Cancelled runs can be completely deleted.
        // Generated or Paid runs must be retained for audit/ledger integrity, 
        // unless they are explicitly cancelled first.
        if (run.Status is PayrollRunStatus.Generated or PayrollRunStatus.Paid)
        {
            throw new ApiException(
                409,
                $"Cannot delete a payroll run in {run.Status} status. You must Cancel it first.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await organizationLeaveEncashment.ApplyRunTransitionAsync(run.PaySlips, false, ct);

        foreach (var slip in run.PaySlips.Where(p => p.EmployeeSeparationId.HasValue))
            dbContext.PaySlips.Remove(slip);
        dbContext.PayrollRuns.Remove(run);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}