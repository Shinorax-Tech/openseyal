using System.Globalization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

[BatchLimits(500)]
public class BatchUpdatePublicHolidayRequest
{
    public List<UpdatePublicHolidayItem> Updates { get; set; } = [];
}

public class UpdatePublicHolidayItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public PublicHolidayType Type { get; set; }
    public Guid? BranchId { get; set; }
}

public class BatchUpdatePublicHolidayValidator : Validator<BatchUpdatePublicHolidayRequest>
{
    public BatchUpdatePublicHolidayValidator()
    {
        RuleFor(x => x.Updates)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class UpdatePublicHolidayItemValidator : Validator<UpdatePublicHolidayItem>
{
    public UpdatePublicHolidayItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Holiday name is required.")
            .MaximumLength(256).WithMessage("Holiday name cannot exceed 256 characters.");

        RuleFor(x => x.Type).IsInEnum().WithMessage("Invalid holiday type.");
    }
}

public class BatchUpdatePublicHolidayEndpoint(AppDbContext dbContext,
                                              ICurrentUserService currentUser)
    : Endpoint<BatchUpdatePublicHolidayRequest, BatchOperationResponse, BatchUpdatePublicHolidayMapper>
{
    public override void Configure()
    {
        Patch("public-holidays/batch");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(BatchUpdatePublicHolidayRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Updates.Count };
        var itemValidator = new UpdatePublicHolidayItemValidator();
        var ids = req.Updates.Select(u => u.Id).ToList();

        var holidays = await dbContext.PublicHolidays
                                      .AuthorizeScope(
                                          currentUser,
                                          AppPermissions.PublicHolidaysManage).Where(h => ids.Contains(h.Id))
                                      .ToListAsync(ct);
        var organizationId = holidays.FirstOrDefault()?.OrganizationId;

        var validBranchIds = new HashSet<Guid>();
        var existingSet = new HashSet<(string Name, DateOnly Date, Guid? BranchId)>();

        if (organizationId.HasValue)
        {
            var requiredBranchIds = req.Updates.Where(u => u.BranchId.HasValue).Select(u => u.BranchId!.Value)
                                       .Distinct().ToList();

            if (requiredBranchIds.Count != 0)
            {
                validBranchIds = await dbContext.Branches
                                                .Where(b => b.OrganizationId == organizationId.Value &&
                                                            requiredBranchIds.Contains(b.Id))
                                                .Select(b => b.Id).ToHashSetAsync(ct);
            }

            var dbExisting = await dbContext.PublicHolidays
                                            .Where(h => h.OrganizationId == organizationId.Value && !ids.Contains(h.Id))
                                            .Select(h => new { h.Name, h.Date, h.BranchId })
                                            .ToListAsync(ct);

            existingSet = dbExisting
                          .Select(h => (Name: h.Name.ToLower(CultureInfo.InvariantCulture), h.Date, h.BranchId))
                          .ToHashSet();
        }

        var combinationsInBatch = new HashSet<(string Name, DateOnly Date, Guid? BranchId)>();

        for (var i = 0; i < req.Updates.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Updates[i];

            if (!currentUser.CanAccess(AppPermissions.PublicHolidaysManage, update.BranchId))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 403,
                        Errors = new() { ["BranchId"] = ["Branch is outside your administrative scope."] }
                    });

                continue;
            }

            var valResult = await itemValidator.ValidateAsync(update, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var holiday = holidays.FirstOrDefault(h => h.Id == update.Id);

            if (holiday == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (update.BranchId.HasValue && !validBranchIds.Contains(update.BranchId.Value))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["BranchId"] = ["Invalid branch."] }
                    });

                continue;
            }

            var key = (Name: update.Name.ToLower(CultureInfo.InvariantCulture), update.Date, update.BranchId);

            if (combinationsInBatch.Contains(key) || existingSet.Contains(key))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Duplicate"] = ["Already exists."] }
                    });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(update.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["IfMatch"] = ["Invalid format."] }
                    });

                continue;
            }

            Map.UpdateEntity(update, holiday);

            dbContext.Entry(holiday).Property(h => h.xmin).OriginalValue = xmin;

            if (await itemSavepoint.SaveAsync(ct))
            {
                combinationsInBatch.Add(key);
                response.Successful.Add(
                    new()
                    {
                        Index = i, Id = holiday.Id, Status = 200,
                        ConcurrencyToken = holiday.xmin.ToString()
                    });
            }
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class
    BatchUpdatePublicHolidayMapper : Mapper<BatchUpdatePublicHolidayRequest, BatchOperationResponse, PublicHoliday>
{
    public void UpdateEntity(UpdatePublicHolidayItem update, PublicHoliday holiday)
    {
        holiday.Name = update.Name;
        holiday.Date = update.Date;
        holiday.Type = update.Type;
        holiday.BranchId = update.BranchId;
    }
}