using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

[BatchLimits(100)]
public class BatchDeleteWorkWeekProfileRequest
{
    public List<BatchDeleteWorkWeekProfileItem> Items { get; set; } = [];
}

public class BatchDeleteWorkWeekProfileItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteWorkWeekProfileValidator : Validator<BatchDeleteWorkWeekProfileRequest>
{
    public BatchDeleteWorkWeekProfileValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteWorkWeekProfileItemValidator : Validator<BatchDeleteWorkWeekProfileItem>
{
    public BatchDeleteWorkWeekProfileItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteWorkWeekProfileEndpoint(AppDbContext dbContext,
                                                ICurrentUserService currentUser)
    : Endpoint<BatchDeleteWorkWeekProfileRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("work-week-profiles/batch/delete");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(BatchDeleteWorkWeekProfileRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteWorkWeekProfileItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var profiles = await dbContext.WorkWeekProfiles.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.AttendanceManage)
                                      .Include(w => w.Branches)
                                      .Include(w => w.Assignments)
                                      .Where(w => ids.Contains(w.Id))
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

            var profile = profiles.FirstOrDefault(p => p.Id == reqItem.Id);

            if (profile == null)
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
            dbContext.Entry(profile).Property(e => e.xmin).OriginalValue = xmin;

            if (profile.Branches.Count != 0)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Branches"] = ["Active branches assigned."] }
                    });

                continue;
            }

            if (profile.Assignments.Select(a => a.EmployeeId).Distinct().Count() != 0)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Employees"] = ["Active employees assigned."] }
                    });

                continue;
            }

            dbContext.WorkWeekProfiles.Remove(profile);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}