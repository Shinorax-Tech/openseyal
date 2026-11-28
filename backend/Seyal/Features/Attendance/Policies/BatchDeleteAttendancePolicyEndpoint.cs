using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

[BatchLimits(500)]
public class BatchDeleteAttendancePolicyRequest
{
    public List<BatchDeleteAttendancePolicyItem> Items { get; set; } = [];
}

public class BatchDeleteAttendancePolicyItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteAttendancePolicyValidator : Validator<BatchDeleteAttendancePolicyRequest>
{
    public BatchDeleteAttendancePolicyValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteAttendancePolicyItemValidator : Validator<BatchDeleteAttendancePolicyItem>
{
    public BatchDeleteAttendancePolicyItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteAttendancePolicyEndpoint(AppDbContext dbContext,
                                                 ICurrentUserService currentUser)
    : Endpoint<BatchDeleteAttendancePolicyRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("attendance-policies/batch/delete");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(BatchDeleteAttendancePolicyRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteAttendancePolicyItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var policies = await dbContext.AttendancePolicies
                                      .AuthorizeScope(
                                          currentUser,
                                          AppPermissions.AttendanceManage).Where(p => ids.Contains(p.Id))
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

            var policy = policies.FirstOrDefault(p => p.Id == reqItem.Id);

            if (policy == null)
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
            dbContext.Entry(policy).Property(e => e.xmin).OriginalValue = xmin;

            dbContext.AttendancePolicies.Remove(policy);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}