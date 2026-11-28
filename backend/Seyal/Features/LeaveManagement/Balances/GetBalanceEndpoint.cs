using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

public class GetBalanceRequest
{
    public Guid Id { get; set; }
}

public class GetBalanceEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetBalanceRequest, EmployeeBalanceResponse>
{
    public override void Configure()
    {
        Get("balances/{id}");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetBalanceRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var balance = await dbContext.LeaveBalances.AuthorizeScope(
                                         currentUser,
                                         AppPermissions.LeavesRead,
                                         true,
                                         true)
                                     .AsNoTracking()
                                     .Include(lb => lb.Employee)
                                     .ThenInclude(e => e.User)
                                     .Include(lb => lb.Employee).ThenInclude(e => e.Branch)
                                     .Include(lb => lb.Employee).ThenInclude(e => e.Department)
                                     .FirstOrDefaultAsync(lb => lb.Id == req.Id, ct);

        if (balance == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new EmployeeBalanceResponse
        {
            DeletedAt = balance.DeletedAt,
            Id = balance.Id,
            EmployeeId = balance.EmployeeId,
            EmployeeCode = balance.Employee.EmployeeCode,
            EmployeeName = balance.Employee.User.FirstName + " " + balance.Employee.User.LastName,
            BranchId = balance.Employee.BranchId,
            BranchName = balance.Employee.Branch?.Name,
            LeaveType = balance.LeaveType,
            DepartmentId = balance.Employee.DepartmentId,
            DepartmentName = balance.Employee.Department?.Name,
            AccruedBalance = balance.Balance,
            PendingDays = balance.PendingDays,
            ConcurrencyToken = balance.xmin.ToString()
        };

        await BalanceAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [response], ct);
        await Send.OkAsync(response, ct);
    }
}