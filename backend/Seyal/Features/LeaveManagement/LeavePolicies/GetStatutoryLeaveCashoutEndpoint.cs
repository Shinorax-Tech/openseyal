using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Reads a frozen statutory payout approval.</summary>
public sealed record GetStatutoryLeaveCashoutRequest
{
    public Guid Id { get; init; }
}

public sealed class GetStatutoryLeaveCashoutEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetStatutoryLeaveCashoutRequest, StatutoryLeaveCashoutResponse>
{
    public override void Configure()
    {
        Get("earned-coverage/cashouts/{id}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(GetStatutoryLeaveCashoutRequest req, CancellationToken ct)
    {
        var quote = await db.StatutoryLeaveCashouts.AsNoTracking().AuthorizeScope(user, AppPermissions.LeavesManage)
                            .FirstOrDefaultAsync(q => q.Id == req.Id, ct);

        if (quote == null || !user.CanAccess(AppPermissions.PayrollRun, quote.BranchId, quote.DepartmentId))
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await Send.OkAsync(StatutoryLeaveCashoutResponse.From(quote), ct);
    }
}