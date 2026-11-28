using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

public class DeleteBalanceRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteBalanceEndpoint(AppDbContext dbContext,
                                   ICurrentUserService currentUser,
                                   DeleteBalanceItemMapper mapper)
    : Endpoint<DeleteBalanceRequest>
{
    public override void Configure()
    {
        Delete("balances/{id}");
        Group<LeaveGroup>();
        Definition.RequirePermission(BalanceAccess.ManagementPermission);
    }

    public override async Task HandleAsync(DeleteBalanceRequest req, CancellationToken ct)
    {
        var balance = await dbContext.LeaveBalances
                                     .Managed(currentUser).FirstOrDefaultAsync(b => b.Id == req.Id, ct);

        if (balance == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(balance, req.IfMatch);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        if (balance.LeaveType == LeaveType.Earned &&
            await BalanceAccess.EmployeesWithOpenEncashment(dbContext)
                               .ContainsAsync(balance.EmployeeId, ct))
            throw new ApiException(409, "The balance has an open leave encashment.");
        if (balance.LeaveType == LeaveType.Earned &&
            await BalanceAccess.EmployeesWithStatutoryBalance(dbContext)
                               .ContainsAsync(balance.EmployeeId, ct))
            throw new ApiException(409, "The balance includes protected statutory entitlement.");

        try
        {
            // Write a debit entry to offset the active balance before soft-deletion
            var transactionRecord = mapper.ToEntity(balance, currentUser.OrganizationId!.Value);
            dbContext.LeaveTransactions.Add(transactionRecord);

            dbContext.LeaveBalances.Remove(balance);

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await Send.NoContentAsync(ct);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync(ct);

            throw;
        }
    }
}

public sealed class DeleteBalanceItemMapper : Mapper<LeaveBalance, object, LeaveTransaction>
{
    public LeaveTransaction ToEntity(LeaveBalance r, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = r.EmployeeId,
            LeaveType = r.LeaveType,
            Type = LeaveTransactionType.Debit,
            Change = -r.Balance,
            Note = "Leave balance deleted"
        };
}