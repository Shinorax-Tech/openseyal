using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

public class RestoreBalanceRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreBalanceEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RestoreBalanceRequest, EmployeeBalanceResponse>
{
    public override void Configure()
    {
        Post("balances/{id}/restore");
        Group<LeaveGroup>();
        Definition.RequirePermission(BalanceAccess.ManagementPermission);
    }

    public override async Task HandleAsync(RestoreBalanceRequest req, CancellationToken ct)
    {
        var balance = await dbContext.LeaveBalances.Managed(currentUser)
                                     .IgnoreQueryFilters(["SoftDelete"])
                                     .Include(b => b.Employee)
                                     .ThenInclude(e => e.User)
                                     .Include(b => b.Employee).ThenInclude(e => e.Branch)
                                     .Include(b => b.Employee).ThenInclude(e => e.Department)
                                     .FirstOrDefaultAsync(b => b.Id == req.Id && b.DeletedAt != null, ct);

        if (balance == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Uniqueness check: Ensure we do not restore a duplicate active record
        var duplicateExists = await BalanceAccess.DuplicateIds(dbContext).AnyAsync(id => id == balance.Id, ct);

        if (duplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore because another active balance for this leave type already exists.");
        }

        dbContext.RequireVersion(balance, req.IfMatch);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            balance.DeletedAt = null;

            // Re-credit the restored balance back into the audit trail
            var transactionRecord = new LeaveTransaction
            {
                OrganizationId = currentUser.OrganizationId!.Value,
                EmployeeId = balance.EmployeeId,
                LeaveType = balance.LeaveType,
                Type = LeaveTransactionType.Credit,
                Change = balance.Balance,
                Note = "Leave balance restored"
            };
            dbContext.LeaveTransactions.Add(transactionRecord);

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            var response = new EmployeeBalanceResponse
            {
                Id = balance.Id,
                EmployeeId = balance.EmployeeId,
                EmployeeCode = balance.Employee.EmployeeCode,
                EmployeeName = balance.Employee.User.FirstName + " " + balance.Employee.User.LastName,
                BranchId = balance.Employee.BranchId,
                BranchName = balance.Employee.Branch?.Name,
                DepartmentId = balance.Employee.DepartmentId,
                DepartmentName = balance.Employee.Department?.Name,
                LeaveType = balance.LeaveType,
                AccruedBalance = balance.Balance,
                PendingDays = balance.PendingDays,
                ConcurrencyToken = balance.xmin.ToString()
            };
            await BalanceAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [response], ct);
            await Send.OkAsync(response, ct);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync(ct);

            throw;
        }
    }
}