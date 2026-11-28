using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

[BatchLimits(500)]
public class BatchDeletePayDeductionRequest
{
    public List<BatchDeletePayDeductionItem> Items { get; set; } = [];
}

public class BatchDeletePayDeductionItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeletePayDeductionValidator : Validator<BatchDeletePayDeductionRequest>
{
    public BatchDeletePayDeductionValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeletePayDeductionItemValidator : Validator<BatchDeletePayDeductionItem>
{
    public BatchDeletePayDeductionItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeletePayDeductionEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser)
    : Endpoint<BatchDeletePayDeductionRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("batch/delete");
        Group<PayDeductionGroup>();
        Definition.RequirePermission(AppPermissions.PayDeductionsManage);
    }

    public override async Task HandleAsync(BatchDeletePayDeductionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeletePayDeductionItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var deductions = await dbContext.PayDeductions
                                        .AuthorizeScope(
                                            currentUser,
                                            AppPermissions.PayDeductionsManage).Where(d => ids.Contains(d.Id))
                                        .ToListAsync(ct);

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

            var deduction = deductions.FirstOrDefault(d => d.Id == reqItem.Id);

            if (deduction == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(reqItem.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new() { Index = i, Status = 400, Errors = new() { ["IfMatch"] = ["Invalid token format."] } });

                continue;
            }
            dbContext.Entry(deduction).Property(e => e.xmin).OriginalValue = xmin;

            dbContext.PayDeductions.Remove(deduction);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}