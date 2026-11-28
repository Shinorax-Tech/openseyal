using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Salaries;

public class GetSalaryRequest
{
    public Guid Id { get; set; }
}

public class GetSalaryEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSalaryRequest, SalaryResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<SalaryGroup>();
    }

    public override async Task HandleAsync(GetSalaryRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var salary = await dbContext.Salaries.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.PayrollRead,
                                        true)
                                    .AsNoTracking()
                                    .Where(s => s.Id == req.Id)
                                    .Select(SalaryResponse.Projection(dbContext.Branches))
                                    .FirstOrDefaultAsync(ct);

        if (salary == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Access Control
        var hasReadPermission = HttpContext.User.HasClaim("permissions", AppPermissions.PayrollRead);
        var isSelf = salary.EmployeeId == currentUser.EmployeeId;

        if (!hasReadPermission && !isSelf)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        await Send.OkAsync(salary, ct);
    }
}