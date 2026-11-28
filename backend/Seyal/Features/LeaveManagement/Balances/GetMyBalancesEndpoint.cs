using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

public class GetMyBalancesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : EndpointWithoutRequest<List<LeaveBalanceResponse>>
{
    public override void Configure()
    {
        Get("balances/me");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var dbBalances = await dbContext.LeaveBalances.AuthorizeScope(currentUser, "", true)
                                        .AsNoTracking()
                                        .Where(lb => lb.EmployeeId == currentUser.EmployeeId)
                                        .Select(lb => new LeaveBalanceResponse
                                        {
                                            LeaveType = lb.LeaveType,
                                            AccruedBalance = lb.Balance,
                                            PendingDays = lb.PendingDays
                                        })
                                        .ToDictionaryAsync(lb => lb.LeaveType, ct);

        var statutory = await dbContext.StatutoryLeaveLots.AsNoTracking()
                                       .Where(l => l.EmployeeId == currentUser.EmployeeId)
                                       .GroupBy(l => l.EmployeeId)
                                       .Select(g => new
                                       {
                                           Accrued = g.Sum(l => l.RemainingDays),
                                           Protected = g.Sum(l => l.ProtectedRefusal ? l.RemainingDays : 0m),
                                           Payable = g.Sum(l => l.PayableDays)
                                       }).SingleOrDefaultAsync(ct);

        if (statutory != null)
        {
            if (!dbBalances.TryGetValue(LeaveType.Earned, out var earned))
            {
                earned = new() { LeaveType = LeaveType.Earned };
                dbBalances.Add(LeaveType.Earned, earned);
            }
            earned.StatutoryAccruedDays = statutory.Accrued;
            earned.RefusedCarryForwardDays = statutory.Protected;
            earned.StatutoryPayableDays = statutory.Payable;
        }

        // Generate a response containing all leave types, defaulting to 0 if no record exists
        var response = Enum.GetValues<LeaveType>()
                           .Select(lt => dbBalances.GetValueOrDefault(lt) ??
                                         new LeaveBalanceResponse
                                         {
                                             LeaveType = lt
                                         })
                           .ToList();

        await Send.OkAsync(response, ct);
    }
}