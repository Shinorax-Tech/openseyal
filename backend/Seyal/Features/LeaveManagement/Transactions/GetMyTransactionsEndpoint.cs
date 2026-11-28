using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Transactions;

public class GetMyTransactionsRequest : GridifyQuery { }

public class GetMyTransactionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyTransactionsRequest, Paging<LeaveTransactionResponse>>
{
    public override void Configure()
    {
        Get("transactions/me");
        Group<LeaveGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyTransactionsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.LeaveTransactions.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(lt => lt.EmployeeId == currentUser.EmployeeId);

        var result = await query
                           .Select(lt => new LeaveTransactionResponse
                           {
                               DeletedAt = lt.DeletedAt,
                               Id = lt.Id,
                               EmployeeId = lt.EmployeeId,
                               EmployeeCode = lt.Employee.EmployeeCode,
                               EmployeeName = lt.Employee.User.FirstName + " " + lt.Employee.User.LastName,
                               BranchId = lt.BranchId,
                               BranchName = lt.BranchName,
                               DepartmentId = lt.DepartmentId,
                               DepartmentName = lt.DepartmentName,
                               LeaveType = lt.LeaveType,
                               Type = lt.Type,
                               Change = lt.Change,
                               ReferenceId = lt.ReferenceId,
                               Note = lt.Note,
                               CreatedAt = lt.CreatedAt
                           })
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}