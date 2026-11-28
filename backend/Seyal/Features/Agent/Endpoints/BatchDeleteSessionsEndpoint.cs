using FluentValidation;
using Seyal.Data;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Endpoints;

[BatchLimits(100)]
public class BatchDeleteSessionsRequest
{
    public List<BatchDeleteSessionItem> Items { get; set; } = [];
}

public class BatchDeleteSessionItem
{
    public Guid Id { get; set; }

    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteSessionsValidator : Validator<BatchDeleteSessionsRequest>
{
    public BatchDeleteSessionsValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteSessionItemValidator : Validator<BatchDeleteSessionItem>
{
    public BatchDeleteSessionItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteSessionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<BatchDeleteSessionsRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("sessions/batch/delete");
        Group<AgentGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(BatchDeleteSessionsRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteSessionItemValidator();
        var employeeId = currentUser.EmployeeId!.Value;

        var ids = req.Items.Select(i => i.Id).ToList();

        // Only fetch sessions owned by this specific employee
        var sessions = await dbContext.AgentSessions
                                      .Where(s => s.EmployeeId == employeeId && ids.Contains(s.Id))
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

            var session = sessions.FirstOrDefault(s => s.Id == reqItem.Id);

            if (session == null)
            {
                // Return 404 if it doesn't exist OR if it belongs to someone else
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(reqItem.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new() { Index = i, Status = 400, Errors = new() { ["IfMatch"] = ["Invalid token format."] } });

                continue;
            }
            dbContext.Entry(session).Property(e => e.xmin).OriginalValue = xmin;

            dbContext.AgentSessions.Remove(session);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}