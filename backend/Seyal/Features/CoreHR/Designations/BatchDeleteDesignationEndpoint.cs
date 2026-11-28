using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Designations;

[BatchLimits(500)]
public class BatchDeleteDesignationRequest
{
    public List<BatchDeleteDesignationItem> Items { get; set; } = [];
}

public class BatchDeleteDesignationItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteDesignationValidator : Validator<BatchDeleteDesignationRequest>
{
    public BatchDeleteDesignationValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteDesignationItemValidator : Validator<BatchDeleteDesignationItem>
{
    public BatchDeleteDesignationItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header equivalent is required.");
    }
}

public class BatchDeleteDesignationEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser)
    : Endpoint<BatchDeleteDesignationRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("designations/batch/delete");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
    }

    public override async Task HandleAsync(BatchDeleteDesignationRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteDesignationItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var designations = await dbContext.Designations.AuthorizeScope(
                                              currentUser,
                                              AppPermissions.DesignationsManage)
                                          .Include(d => d.SubDesignations)
                                          .Where(d => ids.Contains(d.Id))
                                          .ToListAsync(ct);

        // Match individual deletion: historical assignments do not represent current occupancy.
        var occupiedDesignationIds = await dbContext.Employees
                                                    .Where(e => e.DesignationId != null &&
                                                                ids.Contains(e.DesignationId.Value))
                                                    .Select(e => e.DesignationId!.Value)
                                                    .Distinct()
                                                    .ToHashSetAsync(ct);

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

            var designation = designations.FirstOrDefault(d => d.Id == reqItem.Id);

            if (designation == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (occupiedDesignationIds.Contains(designation.Id))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Employees"] = ["Cannot delete with active employees."] }
                    });

                continue;
            }

            var hasOrphanedSubs = designation.SubDesignations.Any(sub => !ids.Contains(sub.Id));

            if (hasOrphanedSubs)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["SubDesignations"] = ["Active sub-designations exist."] }
                    });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(reqItem.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["IfMatch"] = ["Invalid format."] }
                    });

                continue;
            }

            dbContext.Entry(designation).Property(d => d.xmin).OriginalValue = xmin;
            dbContext.Designations.Remove(designation);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}