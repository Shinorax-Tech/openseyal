using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Transactions;

public class GetTransactionRequest
{
    public Guid Id { get; set; }
}

public class GetTransactionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetTransactionRequest, LeaveTransactionResponse>
{
    public override void Configure()
    {
        Get("transactions/{id}");
        Group<LeaveGroup>();
    }

    public override async Task HandleAsync(GetTransactionRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var transaction = await dbContext.LeaveTransactions.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.LeavesRead,
                                             true,
                                             true)
                                         .AsNoTracking()
                                         .Include(t => t.Employee)
                                         .ThenInclude(e => e.User)
                                         .Include(t => t.Employee).ThenInclude(e => e.Branch)
                                         .Include(t => t.Employee).ThenInclude(e => e.Department)
                                         .FirstOrDefaultAsync(t => t.Id == req.Id, ct);

        if (transaction == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new LeaveTransactionResponse
        {
            DeletedAt = transaction.DeletedAt,
            Id = transaction.Id,
            EmployeeId = transaction.EmployeeId,
            EmployeeCode = transaction.Employee.EmployeeCode,
            EmployeeName = transaction.Employee.User.FirstName + " " + transaction.Employee.User.LastName,
            BranchId = transaction.BranchId,
            BranchName = transaction.BranchName,
            DepartmentId = transaction.DepartmentId,
            DepartmentName = transaction.DepartmentName,
            LeaveType = transaction.LeaveType,
            Type = transaction.Type,
            Change = transaction.Change,
            ReferenceId = transaction.ReferenceId,
            Note = transaction.Note,
            CreatedAt = transaction.CreatedAt
        };

        await Send.OkAsync(response, ct);
    }
}