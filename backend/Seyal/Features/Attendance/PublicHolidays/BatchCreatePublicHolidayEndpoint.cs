using System.Globalization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

[BatchLimits(1000)]
public class BatchCreatePublicHolidayRequest
{
    public List<BatchCreatePublicHolidayItem> Holidays { get; set; } = [];
}

public class BatchCreatePublicHolidayItem
{
    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public PublicHolidayType Type { get; set; }
    public Guid? BranchId { get; set; }
}

public class BatchCreatePublicHolidayValidator : Validator<BatchCreatePublicHolidayRequest>
{
    public BatchCreatePublicHolidayValidator()
    {
        RuleFor(x => x.Holidays)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchCreatePublicHolidayItemValidator : Validator<BatchCreatePublicHolidayItem>
{
    public BatchCreatePublicHolidayItemValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Holiday name is required.")
            .MaximumLength(256).WithMessage("Holiday name cannot exceed 256 characters.");

        RuleFor(x => x.Type).IsInEnum().WithMessage("Invalid holiday type.");
    }
}

public class BatchCreatePublicHolidayEndpoint(AppDbContext dbContext,
                                              ICurrentUserService currentUser,
                                              BatchCreatePublicHolidayItemMapper mapper)
    : Endpoint<BatchCreatePublicHolidayRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("public-holidays/batch");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(BatchCreatePublicHolidayRequest req, CancellationToken ct)
    {
        var response = new BatchOperationResponse { TotalProcessed = req.Holidays.Count };
        var organizationId = currentUser.OrganizationId!.Value;
        var itemValidator = new BatchCreatePublicHolidayItemValidator();

        var requiredBranchIds = req.Holidays.Where(h => h.BranchId.HasValue).Select(h => h.BranchId!.Value).Distinct()
                                   .ToList();
        var validBranchIds = requiredBranchIds.Count != 0
                                 ? await dbContext.Branches.Where(b
                                                      => b.OrganizationId == organizationId &&
                                                         requiredBranchIds.Contains(b.Id))
                                                  .Select(b => b.Id).ToHashSetAsync(ct)
                                 : [];

        // Fetch existing holidays to check for duplicates
        var existingHolidays = await dbContext.PublicHolidays.AuthorizeScope(
                                                  currentUser,
                                                  AppPermissions.PublicHolidaysManage)
                                              .Where(h => h.OrganizationId == organizationId)
                                              .Select(h => new { h.Name, h.Date, h.BranchId })
                                              .ToListAsync(ct);

        var existingSet = existingHolidays
                          .Select(h => (Name: h.Name.ToLower(CultureInfo.InvariantCulture), h.Date, h.BranchId))
                          .ToHashSet();

        var toAdd = new List<PublicHoliday>();
        var combinationsInBatch = new HashSet<(string Name, DateOnly Date, Guid? BranchId)>();

        for (var i = 0; i < req.Holidays.Count; i++)
        {
            var item = req.Holidays[i];

            if (!currentUser.CanAccess(AppPermissions.PublicHolidaysManage, item.BranchId))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 403,
                        Errors = new() { ["BranchId"] = ["Branch is outside your administrative scope."] }
                    });

                continue;
            }

            var valResult = await itemValidator.ValidateAsync(item, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            if (item.BranchId.HasValue && !validBranchIds.Contains(item.BranchId.Value))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["BranchId"] = ["Invalid branch."] }
                    });

                continue;
            }

            var key = (Name: item.Name.ToLower(CultureInfo.InvariantCulture), item.Date, item.BranchId);

            if (combinationsInBatch.Contains(key) || existingSet.Contains(key))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                        {
                            ["Duplicate"] = ["A holiday with this name and date already exists for the targeted scope."]
                        }
                    });

                continue;
            }

            var holiday = mapper.ToEntity(item, currentUser.OrganizationId!.Value);

            toAdd.Add(holiday);
            combinationsInBatch.Add(key);
            response.Successful.Add(new() { Index = i, Status = 201 });
        }

        await BatchSaveHelper.SaveCreatedAsync(dbContext, response, toAdd, ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class BatchCreatePublicHolidayItemMapper : Mapper<BatchCreatePublicHolidayItem, object, PublicHoliday>
{
    public PublicHoliday ToEntity(BatchCreatePublicHolidayItem r, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            Name = r.Name,
            Date = r.Date,
            Type = r.Type,
            BranchId = r.BranchId
        };
}