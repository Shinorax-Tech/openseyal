using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

[BatchLimits(500)]
public class BatchDeleteShiftRequest
{
    public List<BatchDeleteShiftItem> Items { get; set; } = [];
}

public class BatchDeleteShiftItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteShiftValidator : Validator<BatchDeleteShiftRequest>
{
    public BatchDeleteShiftValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteShiftItemValidator : Validator<BatchDeleteShiftItem>
{
    public BatchDeleteShiftItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteShiftEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser)
    : Endpoint<BatchDeleteShiftRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("shifts/batch/delete");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(BatchDeleteShiftRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteShiftItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var shifts = await dbContext.Shifts.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.AttendanceManage)
                                    .Include(s => s.Assignments)
                                    .Where(s => ids.Contains(s.Id))
                                    .ToListAsync(ct);

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var reqItem = req.Items[i];

            var valResult = await itemValidator.ValidateAsync(reqItem, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors
                                      .GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var shift = shifts.FirstOrDefault(s => s.Id == reqItem.Id);

            if (shift == null)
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
            dbContext.Entry(shift).Property(e => e.xmin).OriginalValue = xmin;

            if (shift.Assignments.Select(a => a.EmployeeId).Distinct().Count() != 0)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Employees"] = ["Cannot delete shift with active employees assigned."] }
                    });

                continue;
            }

            dbContext.Shifts.Remove(shift);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}