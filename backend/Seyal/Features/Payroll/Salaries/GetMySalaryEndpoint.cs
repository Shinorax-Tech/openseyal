using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Salaries;

public class GetMySalaryEndpoint(AppDbContext dbContext, ICurrentUserService currentUser, TimeProvider timeProvider)
    : EndpointWithoutRequest<SalaryResponse>
{
    public override void Configure()
    {
        Get("me");
        Group<SalaryGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var employeeId = currentUser.EmployeeId!.Value;
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        // Fetch the currently active salary (or the upcoming one if none is currently active)
        var salary = await dbContext.Salaries.AuthorizeScope(currentUser, "", true)
                                    .AsNoTracking()
                                    .Where(s => s.EmployeeId == employeeId &&
                                                (s.EffectiveTo == null || s.EffectiveTo >= today))
                                    .OrderBy(s => s.EffectiveFrom)
                                    .Select(SalaryResponse.Projection(dbContext.Branches))
                                    .FirstOrDefaultAsync(ct);

        if (salary == null)
        {
            // Fallback to the latest historical salary if they have no active/future salary
            salary = await dbContext.Salaries.AuthorizeScope(currentUser, "", true)
                                    .AsNoTracking()
                                    .Where(s => s.EmployeeId == employeeId)
                                    .OrderByDescending(s => s.EffectiveTo)
                                    .Select(SalaryResponse.Projection(dbContext.Branches))
                                    .FirstOrDefaultAsync(ct);

            if (salary == null)
            {
                await Send.NotFoundAsync(ct);

                return;
            }
        }

        await Send.OkAsync(salary, ct);
    }
}