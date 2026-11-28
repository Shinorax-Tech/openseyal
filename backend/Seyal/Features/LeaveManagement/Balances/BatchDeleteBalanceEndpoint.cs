using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Balances;

[BatchLimits(500)]
public class BatchDeleteBalanceRequest
{
    public List<BatchDeleteBalanceItem> Items { get; set; } = [];
}

public class BatchDeleteBalanceItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteBalanceValidator : Validator<BatchDeleteBalanceRequest>
{
    public BatchDeleteBalanceValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteBalanceItemValidator : Validator<BatchDeleteBalanceItem>
{
    public BatchDeleteBalanceItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
    }
}

public class BatchDeleteBalanceEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        DeleteBalanceItemMapper mapper)
    : Endpoint<BatchDeleteBalanceRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("balances/batch/delete");
        Group<LeaveGroup>();
        Definition.RequirePermission(BalanceAccess.ManagementPermission);
    }

    public override async Task HandleAsync(BatchDeleteBalanceRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteBalanceItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var balances = await dbContext.LeaveBalances.Managed(currentUser)
                                      .Where(b => ids.Contains(b.Id))
                                      .ToListAsync(ct);
        var earnedEmployeeIds = balances.Where(b => b.LeaveType == LeaveType.Earned)
                                        .Select(b => b.EmployeeId).Distinct().ToArray();
        var openEncashments = await BalanceAccess.EmployeesWithOpenEncashment(dbContext)
                                                 .Where(id => earnedEmployeeIds.Contains(id)).ToHashSetAsync(ct);
        var statutory = await BalanceAccess.EmployeesWithStatutoryBalance(dbContext)
                                           .Where(id => earnedEmployeeIds.Contains(id)).ToHashSetAsync(ct);

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var reqItem = req.Items[i];

            var valResult = await itemValidator.ValidateAsync(reqItem, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var balance = balances.FirstOrDefault(b => b.Id == reqItem.Id);

            if (balance == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(reqItem.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["IfMatch"] = ["Invalid or missing concurrency token."] }
                    });

                continue;
            }

            if (balance.xmin != xmin)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 412,
                        Errors = new() { ["IfMatch"] = ["The balance has been modified by another user."] }
                    });

                continue;
            }

            if (balance.LeaveType == LeaveType.Earned && openEncashments.Contains(balance.EmployeeId))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Id"] = ["The balance has an open leave encashment."] }
                    });

                continue;
            }

            if (balance.LeaveType == LeaveType.Earned && statutory.Contains(balance.EmployeeId))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Id"] = ["The balance includes protected statutory entitlement."] }
                    });

                continue;
            }

            dbContext.Entry(balance).Property(b => b.xmin).OriginalValue = xmin;

            // Write a debit entry to offset the active balance before soft-deletion
            var transactionRecord = mapper.ToEntity(balance, currentUser.OrganizationId!.Value);

            dbContext.LeaveTransactions.Add(transactionRecord);
            dbContext.LeaveBalances.Remove(balance);

            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}