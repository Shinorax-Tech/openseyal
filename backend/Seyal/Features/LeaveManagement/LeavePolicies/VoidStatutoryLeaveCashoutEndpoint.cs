using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Voids an approved payout that has not been attached to payroll.</summary>
public sealed record VoidStatutoryLeaveCashoutRequest
{
    public Guid Id { get; init; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; init; } = string.Empty;
}

public sealed class VoidStatutoryLeaveCashoutEndpoint(AppDbContext db,
                                                      IEmployeeAssignmentService assignments,
                                                      ICurrentUserService user)
    : Endpoint<VoidStatutoryLeaveCashoutRequest, StatutoryLeaveCashoutResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/cashouts/{id}/void");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(VoidStatutoryLeaveCashoutRequest req, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var quote = await db.StatutoryLeaveCashouts.AuthorizeScope(user, AppPermissions.LeavesManage)
                            .FirstOrDefaultAsync(q => q.Id == req.Id, ct);

        if (quote == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        user.EnsureScope(AppPermissions.PayrollRun, quote.BranchId, quote.DepartmentId);
        await assignments.LockAsync(quote.OrganizationId, quote.EmployeeId, ct);
        await db.Entry(quote).ReloadAsync(ct);
        db.RequireVersion(quote, req.IfMatch);

        if (quote.State != StatutoryLeaveCashoutState.Approved)
            throw new ApiException(409, "Only a cashout awaiting payroll attachment may be voided here.");

        await db.Entry(quote).Collection(q => q.Allocations).Query().Include(a => a.Lot).LoadAsync(ct);
        await StatutoryLeaveCashoutAccounting.ApplyAsync(db, quote, false, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await Send.OkAsync(StatutoryLeaveCashoutResponse.From(quote), ct);
    }
}