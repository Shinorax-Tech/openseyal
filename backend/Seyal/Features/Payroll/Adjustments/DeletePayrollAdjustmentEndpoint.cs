using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Adjustments;

public class DeletePayrollAdjustmentRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeletePayrollAdjustmentEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser,
                                             IEmployeeAssignmentService assignments)
    : Endpoint<DeletePayrollAdjustmentRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<PayrollAdjustmentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(DeletePayrollAdjustmentRequest req, CancellationToken ct)
    {
        var adjustment = await dbContext.PayrollAdjustments
                                        .AuthorizeScope(
                                            currentUser,
                                            AppPermissions.PayrollManage).FirstOrDefaultAsync(a => a.Id == req.Id, ct);

        if (adjustment == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(adjustment, req.IfMatch);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(adjustment.OrganizationId, adjustment.EmployeeId, ct);
        var isLocked = await PayrollAdjustmentPeriods.IsLockedAsync(
                           dbContext,
                           adjustment.EmployeeId,
                           adjustment.PayPeriodStart,
                           adjustment.PayPeriodEnd,
                           ct);

        if (isLocked)
            throw new ApiException(409, "Cannot delete an adjustment linked to a finalized payroll run.");

        dbContext.PayrollAdjustments.Remove(adjustment);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}