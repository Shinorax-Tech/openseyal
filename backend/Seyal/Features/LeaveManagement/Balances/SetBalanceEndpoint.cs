using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

public class SetBalanceRequest
{
    public Guid EmployeeId { get; set; }
    public LeaveType LeaveType { get; set; }
    public decimal Days { get; set; }
    public string? Note { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }
}

public class SetBalanceValidator : Validator<SetBalanceRequest>
{
    public SetBalanceValidator()
    {
        RuleFor(x => x.LeaveType).IsInEnum().WithMessage("Invalid leave type.");

        RuleFor(x => x.Days)
            .NotEqual(0).WithMessage("Adjustment days cannot be zero.")
            .PrecisionScale(18, 2, true);

        RuleFor(x => x.Note)
            .MaximumLength(1024).WithMessage("Note cannot exceed 1024 characters.");
    }
}

public class SetBalanceEndpoint(AppDbContext dbContext,
                                ICurrentUserService currentUser)
    : Endpoint<SetBalanceRequest, EmployeeBalanceResponse, SetBalanceMapper>
{
    public override void Configure()
    {
        Post("balances/{employeeId}");
        Group<LeaveGroup>();
        Definition.RequirePermission(BalanceAccess.ManagementPermission);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(SetBalanceRequest req, CancellationToken ct)
    {
        var employee = await dbContext.Employees.Managed(currentUser)
                                      .Include(e => e.User)
                                      .Include(e => e.Branch)
                                      .Include(e => e.Department)
                                      .FirstOrDefaultAsync(e => e.Id == req.EmployeeId, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Ignore query filters to locate soft-deleted balances for restoration
        var balanceRecord = await dbContext.LeaveBalances.Managed(currentUser)
                                           .IgnoreQueryFilters(["SoftDelete"])
                                           .FirstOrDefaultAsync(
                                               lb => lb.EmployeeId == req.EmployeeId && lb.LeaveType == req.LeaveType,
                                               ct);

        if (balanceRecord != null)
            dbContext.RequireVersion(balanceRecord, req.IfMatch);

        // If the record is soft-deleted, conceptually its active balance is 0
        var currentBalance = balanceRecord is not { DeletedAt: null } ? 0m : balanceRecord.Balance;
        var pendingDays = balanceRecord is not { DeletedAt: null } ? 0m : balanceRecord.PendingDays;
        var newBalance = currentBalance + req.Days;

        if (newBalance - pendingDays < 0m)
            throw new ApiException(409, "The adjustment would make available leave balance negative.");

        if (req.LeaveType == LeaveType.Earned && req.Days < 0m)
        {
            var (remaining, reserved) = await StatutoryLeaveAllocations.ReadTotalsAsync(dbContext, employee.Id, ct);

            if (newBalance < remaining + (pendingDays - reserved))
                throw new ApiException(409, "The adjustment would reduce protected statutory entitlement.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            if (balanceRecord == null)
            {
                balanceRecord = Map.ToEntity(req, newBalance, currentUser.OrganizationId!.Value);
                dbContext.LeaveBalances.Add(balanceRecord);
            }
            else
                Map.UpdateEntity(newBalance, balanceRecord);

            var transactionRecord = Map.ToTransaction(req, req.Days, currentUser.OrganizationId!.Value);

            dbContext.LeaveTransactions.Add(transactionRecord);

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            var response = Map.ToResponse(
                balanceRecord,
                employee.User.FirstName,
                employee.User.LastName,
                employee.EmployeeCode,
                employee.BranchId,
                employee.DepartmentId,
                employee.Branch?.Name,
                employee.Department?.Name);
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

public sealed class SetBalanceMapper : Mapper<SetBalanceRequest, EmployeeBalanceResponse, LeaveBalance>
{
    public LeaveBalance ToEntity(SetBalanceRequest r, decimal newBalance, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = r.EmployeeId,
            LeaveType = r.LeaveType,
            Balance = newBalance
        };

    public LeaveBalance UpdateEntity(decimal newBalance, LeaveBalance e)
    {
        if (e.DeletedAt != null)
            e.PendingDays = 0m;

        e.Balance = newBalance;
        e.DeletedAt = null;

        return e;
    }

    public LeaveTransaction ToTransaction(SetBalanceRequest r, decimal diff, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = r.EmployeeId,
            LeaveType = r.LeaveType,
            Type = diff > 0 ? LeaveTransactionType.Credit : LeaveTransactionType.Debit,
            Change = diff,
            Note = string.IsNullOrWhiteSpace(r.Note) ? "Manual balance override" : r.Note
        };

    public EmployeeBalanceResponse ToResponse(LeaveBalance balance,
                                              string? firstName = null,
                                              string? lastName = null,
                                              string? employeeCode = null,
                                              Guid? branchId = null,
                                              Guid? departmentId = null,
                                              string? branchName = null,
                                              string? departmentName = null)
        => new()
        {
            DeletedAt = balance.DeletedAt,
            Id = balance.Id,
            EmployeeId = balance.EmployeeId,
            EmployeeCode = employeeCode,
            EmployeeName = string.Join(" ", new[] { firstName, lastName }.Where(n => !string.IsNullOrWhiteSpace(n))),
            BranchId = branchId,
            BranchName = branchName,
            DepartmentId = departmentId,
            DepartmentName = departmentName,
            LeaveType = balance.LeaveType,
            AccruedBalance = balance.Balance,
            PendingDays = balance.PendingDays,
            ConcurrencyToken = balance.xmin.ToString()
        };
}