using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class GetMyWfhBalanceEndpoint(AppDbContext db,
                                     ITimezoneService timezone,
                                     TimeProvider clock,
                                     ICurrentUserService user) : EndpointWithoutRequest<WfhBalanceResponse>
{
    public override void Configure()
    {
        Get("balances/me");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().Include(e => e.User)
                               .Include(e => e.Branch).Include(e => e.Department)
                               .FirstOrDefaultAsync(e => e.Id == user.EmployeeId, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        var policy = await WfhRules.PolicyAsync(db, employee.BranchId, ct);

        if (policy is not { IsEnabled: true })
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        var today = await WfhRules.TodayAsync(timezone, clock, user.OrganizationId!.Value, employee.BranchId, ct);
        var period = WfhRules.EffectivePeriod(policy, today);
        var (start, end) = WfhRules.Bounds(period, today, policy.ResetMonth);
        var balance = await db.WfhBalances.AuthorizeScope(user, "", true)
                              .AsNoTracking()
                              .FirstOrDefaultAsync(
                                  b => b.EmployeeId == employee.Id && b.PeriodStart == start && b.PeriodEnd == end,
                                  ct) ??
                      new WfhBalance
                      {
                          OrganizationId = user.OrganizationId.Value,
                          EmployeeId = employee.Id,
                          Period = period,
                          PeriodStart = start,
                          PeriodEnd = end,
                          AllottedDays = WfhRules.EffectiveAllottedDays(policy, today),
                          Employee = employee
                      };
        balance.Employee = employee;
        balance.AllottedDays = WfhRules.EffectiveAllottedDays(policy, today);
        var response = WfhBalanceResponse.From(balance);
        await Send.OkAsync(response, ct);
    }
}