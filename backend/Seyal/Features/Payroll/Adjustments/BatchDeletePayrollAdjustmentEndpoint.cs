using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Adjustments;

[BatchLimits(500)]
public class BatchDeletePayrollAdjustmentRequest
{
    public List<BatchDeletePayrollAdjustmentItem> Items { get; set; } = [];
}

public class BatchDeletePayrollAdjustmentItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeletePayrollAdjustmentValidator : Validator<BatchDeletePayrollAdjustmentRequest>
{
    public BatchDeletePayrollAdjustmentValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeletePayrollAdjustmentItemValidator : Validator<BatchDeletePayrollAdjustmentItem>
{
    public BatchDeletePayrollAdjustmentItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeletePayrollAdjustmentEndpoint(AppDbContext dbContext,
                                                  ICurrentUserService currentUser,
                                                  IEmployeeAssignmentService assignments)
    : Endpoint<BatchDeletePayrollAdjustmentRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("batch/delete");
        Group<PayrollAdjustmentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(BatchDeletePayrollAdjustmentRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeletePayrollAdjustmentItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var adjustments = await dbContext.PayrollAdjustments
                                         .AuthorizeScope(
                                             currentUser,
                                             AppPermissions.PayrollManage).Where(a => ids.Contains(a.Id))
                                         .ToListAsync(ct);
        var employeeIds = adjustments.Select(a => a.EmployeeId).Distinct().ToList();

        foreach (var employeeId in employeeIds.Order())
            await assignments.LockAsync(currentUser.OrganizationId!.Value, employeeId, ct);

        var finalizedSlips = await PayrollAdjustmentPeriods.Finalized(dbContext)
                                                           .Where(p => employeeIds.Contains(p.EmployeeId))
                                                           .Select(p => new
                                                               { p.EmployeeId, p.PayPeriodStart, p.PayPeriodEnd })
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

            var adjustment = adjustments.FirstOrDefault(a => a.Id == reqItem.Id);

            if (adjustment == null)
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
            dbContext.Entry(adjustment).Property(e => e.xmin).OriginalValue = xmin;

            if (finalizedSlips.Any(p =>
                    p.EmployeeId == adjustment.EmployeeId &&
                    p.PayPeriodStart <= adjustment.PayPeriodEnd &&
                    p.PayPeriodEnd >= adjustment.PayPeriodStart))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                            { ["Period"] = ["Cannot delete an adjustment linked to a finalized payroll run."] }
                    });

                continue;
            }

            dbContext.PayrollAdjustments.Remove(adjustment);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}