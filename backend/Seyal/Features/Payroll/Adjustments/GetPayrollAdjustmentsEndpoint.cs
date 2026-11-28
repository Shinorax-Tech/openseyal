using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Adjustments;

public class GetPayrollAdjustmentsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPayrollAdjustmentsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetPayrollAdjustmentsRequest, Paging<PayrollAdjustmentResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<PayrollAdjustmentGroup>();
    }

    public override async Task HandleAsync(GetPayrollAdjustmentsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var hasGlobalPermission = HttpContext.User.HasClaim("permissions", AppPermissions.PayrollRead) ||
                                  HttpContext.User.HasClaim("permissions", AppPermissions.PayrollManage);

        var query = dbContext.PayrollAdjustments.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.PayrollRead, AppPermissions.PayrollManage]).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        if (!hasGlobalPermission)
        {
            query = query.Where(a => a.Employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId) ||
                                     a.EmployeeId == currentUser.EmployeeId);
        }

        var result = await query
                           .Select(
                               PayrollAdjustmentResponse.Projection(
                                   dbContext.Branches,
                                   PayrollAdjustmentPeriods.Finalized(dbContext)))
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}