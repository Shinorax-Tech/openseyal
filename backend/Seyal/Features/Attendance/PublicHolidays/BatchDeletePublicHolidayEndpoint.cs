using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

[BatchLimits(500)]
public class BatchDeletePublicHolidayRequest
{
    public List<BatchDeletePublicHolidayItem> Items { get; set; } = [];
}

public class BatchDeletePublicHolidayItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeletePublicHolidayValidator : Validator<BatchDeletePublicHolidayRequest>
{
    public BatchDeletePublicHolidayValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeletePublicHolidayItemValidator : Validator<BatchDeletePublicHolidayItem>
{
    public BatchDeletePublicHolidayItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeletePublicHolidayEndpoint(AppDbContext dbContext,
                                              ICurrentUserService currentUser)
    : Endpoint<BatchDeletePublicHolidayRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("public-holidays/batch/delete");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(BatchDeletePublicHolidayRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeletePublicHolidayItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var holidays = await dbContext.PublicHolidays
                                      .AuthorizeScope(
                                          currentUser,
                                          AppPermissions.PublicHolidaysManage).Where(h => ids.Contains(h.Id))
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

            var holiday = holidays.FirstOrDefault(h => h.Id == reqItem.Id);

            if (holiday == null)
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
            dbContext.Entry(holiday).Property(e => e.xmin).OriginalValue = xmin;

            dbContext.PublicHolidays.Remove(holiday);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}