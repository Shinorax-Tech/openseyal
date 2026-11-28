using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

public class GetBalancesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetBalancesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetBalancesRequest, Paging<EmployeeBalanceResponse>>
{
    public override void Configure()
    {
        Get("balances");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetBalancesRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.LeaveBalances.AuthorizeScope(
            currentUser,
            AppPermissions.LeavesRead,
            true,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(lb => new EmployeeBalanceResponse
                           {
                               DeletedAt = lb.DeletedAt,
                               Id = lb.Id,
                               EmployeeId = lb.EmployeeId,
                               EmployeeCode = lb.Employee.EmployeeCode,
                               EmployeeName = lb.Employee.User.FirstName + " " + lb.Employee.User.LastName,
                               BranchId = lb.Employee.BranchId,
                               BranchName = lb.Employee.Branch == null ? null : lb.Employee.Branch.Name,
                               DepartmentId = lb.Employee.DepartmentId,
                               DepartmentName = lb.Employee.Department == null ? null : lb.Employee.Department.Name,
                               LeaveType = lb.LeaveType,
                               AccruedBalance = lb.Balance,
                               PendingDays = lb.PendingDays,
                               ConcurrencyToken = lb.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await BalanceAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}