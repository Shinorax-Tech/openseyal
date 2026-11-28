using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

[BatchLimits(500)]
public class BatchSetBalanceRequest
{
    public List<BatchSetBalanceItem> Balances { get; set; } = [];
}

public class BatchSetBalanceItem
{
    public Guid EmployeeId { get; set; }
    public LeaveType LeaveType { get; set; }
    public decimal Days { get; set; }
    public string? Note { get; set; }
    public string? IfMatch { get; set; }
}

public class BatchSetBalanceValidator : Validator<BatchSetBalanceRequest>
{
    public BatchSetBalanceValidator()
    {
        RuleFor(x => x.Balances)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchSetBalanceItemValidator : Validator<BatchSetBalanceItem>
{
    public BatchSetBalanceItemValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty().WithMessage("Employee ID is required.");
        RuleFor(x => x.LeaveType).IsInEnum().WithMessage("Invalid leave type.");
        RuleFor(x => x.Days)
            .NotEqual(0).WithMessage("Adjustment days cannot be zero.")
            .PrecisionScale(18, 2, true);
        RuleFor(x => x.Note).MaximumLength(1024).WithMessage("Note cannot exceed 1024 characters.");
    }
}

public class BatchSetBalanceEndpoint(AppDbContext dbContext,
                                     ICurrentUserService currentUser,
                                     SetBalanceItemMapper mapper)
    : Endpoint<BatchSetBalanceRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("balances/batch");
        Group<LeaveGroup>();
        Definition.RequirePermission(BalanceAccess.ManagementPermission);
    }

    public override async Task HandleAsync(BatchSetBalanceRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Balances.Count };
        var organizationId = currentUser.OrganizationId!.Value;
        var itemValidator = new BatchSetBalanceItemValidator();

        var requestedEmployeeIds = req.Balances.Select(b => b.EmployeeId).Distinct().ToList();

        var employeesExist = await dbContext.Employees.Managed(currentUser)
                                            .Where(e => e.OrganizationId == organizationId &&
                                                        requestedEmployeeIds.Contains(e.Id))
                                            .Select(e => e.Id)
                                            .ToHashSetAsync(ct);

        var balances = await dbContext.LeaveBalances.Managed(currentUser)
                                      .IgnoreQueryFilters(["SoftDelete"])
                                      .Where(lb => requestedEmployeeIds.Contains(lb.EmployeeId))
                                      .ToListAsync(ct);

        var keysInBatch = new HashSet<(Guid EmployeeId, LeaveType Type)>();

        for (var i = 0; i < req.Balances.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var item = req.Balances[i];

            var valResult = await itemValidator.ValidateAsync(item, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            if (!employeesExist.Contains(item.EmployeeId))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 404,
                        Errors = new() { ["EmployeeId"] = ["Employee not found."] }
                    });

                continue;
            }

            var key = (item.EmployeeId, item.LeaveType);

            if (keysInBatch.Contains(key))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new()
                        {
                            ["Duplicate"] =
                                ["Multiple updates for the same employee and leave type in one batch are not allowed."]
                        }
                    });

                continue;
            }

            var balanceRecord =
                balances.SingleOrDefault(lb => lb.EmployeeId == item.EmployeeId && lb.LeaveType == item.LeaveType);
            var currentBalance = balanceRecord is not { DeletedAt: null } ? 0m : balanceRecord.Balance;
            var pendingDays = balanceRecord is not { DeletedAt: null } ? 0m : balanceRecord.PendingDays;
            var newBalance = currentBalance + item.Days;

            if (balanceRecord != null)
            {
                if (string.IsNullOrWhiteSpace(item.IfMatch))
                {
                    response.Failed.Add(
                        new()
                        {
                            Index = i, Status = 400,
                            Errors = new() { ["IfMatch"] = ["If-Match token is required for an existing balance."] }
                        });

                    continue;
                }

                if (!ConcurrencyTokenHelper.TryParseHeader(item.IfMatch, out var xmin))
                {
                    response.Failed.Add(
                        new()
                        {
                            Index = i, Status = 400,
                            Errors = new() { ["IfMatch"] = ["Invalid concurrency token format."] }
                        });

                    continue;
                }

                if (balanceRecord.xmin != xmin)
                {
                    response.Failed.Add(
                        new()
                        {
                            Index = i, Status = 412,
                            Errors = new() { ["IfMatch"] = ["The balance was modified by another user."] }
                        });

                    continue;
                }

                dbContext.Entry(balanceRecord).Property(lb => lb.xmin).OriginalValue = xmin;
            }

            if (newBalance - pendingDays < 0m)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                            { ["Days"] = ["The adjustment would make available leave balance negative."] }
                    });

                continue;
            }

            if (item.LeaveType == LeaveType.Earned && item.Days < 0m)
            {
                var (remaining, reserved) = await StatutoryLeaveAllocations.ReadTotalsAsync(
                                                dbContext,
                                                item.EmployeeId,
                                                ct);

                if (newBalance < remaining + (pendingDays - reserved))
                {
                    response.Failed.Add(
                        new()
                        {
                            Index = i, Status = 409,
                            Errors = new()
                                { ["Days"] = ["The adjustment would reduce protected statutory entitlement."] }
                        });

                    continue;
                }
            }

            var isNew = false;

            if (balanceRecord == null)
            {
                balanceRecord = mapper.ToEntity(item, newBalance, currentUser.OrganizationId!.Value);
                dbContext.LeaveBalances.Add(balanceRecord);
                isNew = true;
            }
            else
                mapper.UpdateEntity(newBalance, balanceRecord);

            var transactionRecord = mapper.ToTransaction(item, item.Days, currentUser.OrganizationId!.Value);

            dbContext.LeaveTransactions.Add(transactionRecord);

            if (await itemSavepoint.SaveAsync(ct))
            {
                response.Successful.Add(
                    new()
                    {
                        Index = i, Status = isNew ? 201 : 200, Id = balanceRecord.Id,
                        ConcurrencyToken = balanceRecord.xmin.ToString()
                    });
                if (isNew)
                    balances.Add(balanceRecord);
                keysInBatch.Add(key);
            }
        }

        await transaction.CommitAsync(ct);
        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class SetBalanceItemMapper : Mapper<BatchSetBalanceItem, object, LeaveBalance>
{
    public LeaveBalance ToEntity(BatchSetBalanceItem r, decimal newBalance, Guid organizationId)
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

    public LeaveTransaction ToTransaction(BatchSetBalanceItem r, decimal diff, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = r.EmployeeId,
            LeaveType = r.LeaveType,
            Type = diff > 0 ? LeaveTransactionType.Credit : LeaveTransactionType.Debit,
            Change = diff,
            Note = string.IsNullOrWhiteSpace(r.Note) ? "Manual balance override" : r.Note
        };
}