using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Salaries;

public class GetSalariesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetSalariesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSalariesRequest, Paging<SalaryResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<SalaryGroup>();
    }

    public override async Task HandleAsync(GetSalariesRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.Salaries.AuthorizeScope(
            currentUser,
            AppPermissions.PayrollRead,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        // Salary structures are confidential: non-payroll users may only list their own records.

        var result = await query
                           .Select(SalaryResponse.Projection(dbContext.Branches, false))
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}