using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Departments;

[BatchLimits(500)]
public class BatchDeleteDepartmentRequest
{
    public List<BatchDeleteItem> Items { get; set; } = [];
}

public class BatchDeleteItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteDepartmentValidator : Validator<BatchDeleteDepartmentRequest>
{
    public BatchDeleteDepartmentValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteItemValidator : Validator<BatchDeleteItem>
{
    public BatchDeleteItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header equivalent is required.");
    }
}

public class BatchDeleteDepartmentEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser)
    : Endpoint<BatchDeleteDepartmentRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("departments/batch/delete");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DepartmentsManage);
    }

    public override async Task HandleAsync(BatchDeleteDepartmentRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var departments = await dbContext.Departments.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.DepartmentsManage)
                                         .Where(d => ids.Contains(d.Id))
                                         .ToListAsync(ct);

        // Match individual deletion: historical assignments do not represent current occupancy.
        var occupiedDepartmentIds = await dbContext.Employees
                                                   .Where(e => e.DepartmentId != null &&
                                                               ids.Contains(e.DepartmentId.Value))
                                                   .Select(e => e.DepartmentId!.Value)
                                                   .Distinct()
                                                   .ToHashSetAsync(ct);

        var deptsWithDesignations = (await dbContext.Designations
                                                    .Where(d => ids.Contains(d.DepartmentId))
                                                    .Select(d => d.DepartmentId)
                                                    .Distinct()
                                                    .ToListAsync(ct))
            .ToHashSet();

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

            var dept = departments.FirstOrDefault(d => d.Id == reqItem.Id);

            if (dept == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (occupiedDepartmentIds.Contains(dept.Id))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Employees"] = ["Active employees exist."] }
                    });

                continue;
            }

            if (deptsWithDesignations.Contains(dept.Id))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                        {
                            ["Designations"] =
                            [
                                "Cannot delete this department because designations are currently assigned to it. Reassign or delete them first."
                            ]
                        }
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

            dbContext.Entry(dept).Property(d => d.xmin).OriginalValue = xmin;
            dbContext.Departments.Remove(dept);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}