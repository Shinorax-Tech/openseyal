using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Transactions;

public class GetTransactionsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetTransactionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetTransactionsRequest, Paging<LeaveTransactionResponse>>
{
    public override void Configure()
    {
        Get("transactions");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetTransactionsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.LeaveTransactions.AuthorizeScope(
            currentUser,
            AppPermissions.LeavesRead,
            true,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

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