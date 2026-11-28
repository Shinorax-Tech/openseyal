using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

public class GetPayDeductionsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPayDeductionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetPayDeductionsRequest, Paging<PayDeductionResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<PayDeductionGroup>();
        Definition.AnyPermission(
            AppPermissions.PayDeductionsManage,
            AppPermissions.AttendanceRead,
            AppPermissions.PayrollRead);
    }

    public override async Task HandleAsync(GetPayDeductionsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var hasGlobalPermission = HttpContext.User.HasClaim("permissions", AppPermissions.PayDeductionsManage) ||
                                  HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceRead) ||
                                  HttpContext.User.HasClaim("permissions", AppPermissions.PayrollRead);

        var query = dbContext.PayDeductions.AuthorizeAnyScope(
                                 currentUser,
                                 [
                                     AppPermissions.PayDeductionsManage, AppPermissions.AttendanceRead,
                                     AppPermissions.PayrollRead
                                 ])
                             .AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        // Supervisor security fallback
        if (!hasGlobalPermission)
            query = query.Where(l => l.Employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId));

        var result = await query
                           .Select(PayDeductionResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}