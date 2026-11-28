using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Earnings;

[BatchLimits(500)]
public class BatchDeleteEarningComponentRequest
{
    public List<BatchDeleteEarningComponentItem> Items { get; set; } = [];
}

public class BatchDeleteEarningComponentItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteEarningComponentValidator : Validator<BatchDeleteEarningComponentRequest>
{
    public BatchDeleteEarningComponentValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteEarningComponentItemValidator : Validator<BatchDeleteEarningComponentItem>
{
    public BatchDeleteEarningComponentItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteEarningComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<BatchDeleteEarningComponentRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("batch/delete");
        Group<EarningComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(BatchDeleteEarningComponentRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteEarningComponentItemValidator();
        var organizationId = currentUser.OrganizationId!.Value;
        var ids = req.Items.Select(i => i.Id).ToList();

        var components = await dbContext.EarningComponents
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

            if (!component.IsUserConfigurable)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Id"] = ["System-configured components cannot be deleted."] }
                    });

                continue;
            }

            dbContext.EarningComponents.Remove(component);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}