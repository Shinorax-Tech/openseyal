using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed record GetStatutoryLeaveLotRequest
{
    public Guid Id { get; init; }
}

public sealed record StatutoryLeaveLotResponse(Guid Id,
                                               Guid EmployeeId,
                                               DateOnly PeriodStart,
                                               decimal GrantedDays,
                                               decimal RemainingDays,
                                               decimal ReservedDays,
                                               decimal PayableDays,
                                               decimal CorrectedDays,
                                               bool ProtectedRefusal,
                                               string ConcurrencyToken)
{
    internal static StatutoryLeaveLotResponse From(StatutoryLeaveLot lot)
        => new(
            lot.Id,
            lot.EmployeeId,
            lot.PeriodStart,
            lot.GrantedDays,
            lot.RemainingDays,
            lot.ReservedDays,
            lot.PayableDays,
            lot.Corrections.Sum(c => c.Days),
            lot.ProtectedRefusal,
            lot.xmin.ToString());
}

public sealed class GetStatutoryLeaveLotEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetStatutoryLeaveLotRequest, StatutoryLeaveLotResponse>
{
    public override void Configure()
    {
        Get("earned-coverage/grants/{id}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(GetStatutoryLeaveLotRequest req, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.LeavesManage, null);
        var lot = await db.StatutoryLeaveLots.AsNoTracking().Include(l => l.Corrections)
                          .SingleOrDefaultAsync(l => l.Id == req.Id, ct);

        if (lot == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(StatutoryLeaveLotResponse.From(lot), ct);
    }
}