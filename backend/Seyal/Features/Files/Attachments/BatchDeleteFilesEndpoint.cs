using FluentValidation;
using Seyal.Data;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Files.Attachments;

[BatchLimits(500)]
public class BatchDeleteFilesRequest
{
    public List<BatchDeleteFileItem> Items { get; set; } = [];
}

public class BatchDeleteFileItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteFilesValidator : Validator<BatchDeleteFilesRequest>
{
    public BatchDeleteFilesValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteFileItemValidator : Validator<BatchDeleteFileItem>
{
    public BatchDeleteFileItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteFilesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<BatchDeleteFilesRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("attachments/batch/delete");
        Group<FileGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(BatchDeleteFilesRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteFileItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var files = await dbContext.Files.ScopeFiles(dbContext, currentUser, true)
                                   .Where(f => ids.Contains(f.Id))
                                   .ToListAsync(ct);

        var states = await FileActionAccess.LoadAsync(dbContext, currentUser, ids, ct);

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

            var file = files.FirstOrDefault(f => f.Id == reqItem.Id);

            if (file == null)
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
            dbContext.Entry(file).Property(e => e.xmin).OriginalValue = xmin;

            var denial = FileActionAccess.DeletionDenial(
                (states.GetValueOrDefault(file.Id) ?? new FileActionState { InMutationScope = true }).WithFile(file),
                currentUser,
                HttpContext.User);

            if (denial != null)
            {
                var field = denial.Status == 403 ? "Permissions" : "State";
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = denial.Status,
                        Errors = new() { [field] = [denial.BatchMessage ?? denial.Message] }
                    });

                continue;
            }

            dbContext.Files.Remove(file);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}