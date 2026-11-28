using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Benefits;

[BatchLimits(500)]
public class BatchDeleteBenefitComponentRequest
{
    public List<BatchDeleteBenefitComponentItem> Items { get; set; } = [];
}

public class BatchDeleteBenefitComponentItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteBenefitComponentValidator : Validator<BatchDeleteBenefitComponentRequest>
{
    public BatchDeleteBenefitComponentValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteBenefitComponentItemValidator : Validator<BatchDeleteBenefitComponentItem>
{
    public BatchDeleteBenefitComponentItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteBenefitComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<BatchDeleteBenefitComponentRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("batch/delete");
        Group<BenefitComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(BatchDeleteBenefitComponentRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteBenefitComponentItemValidator();
        var organizationId = currentUser.OrganizationId!.Value;
        var ids = req.Items.Select(i => i.Id).ToList();

        var components = await dbContext.BenefitComponents
                                        .Where(c => c.OrganizationId == organizationId && ids.Contains(c.Id))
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

            var component = components.FirstOrDefault(c => c.Id == reqItem.Id);

            if (component == null)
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
            dbContext.Entry(component).Property(e => e.xmin).OriginalValue = xmin;

            dbContext.BenefitComponents.Remove(component);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}