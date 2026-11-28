using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Separations;

[BatchLimits(500)]
public class BatchUpdateSeparationRequest
{
    public List<UpdateSeparationItem> Updates { get; set; } = [];
}

public class UpdateSeparationItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public SeparationType SeparationType { get; set; }
    public DateOnly? NoticeDate { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool Pf { get; set; }
    public bool SettlementDone { get; set; }
    public DateOnly? SettlementDate { get; set; }
}

public class BatchUpdateSeparationValidator : Validator<BatchUpdateSeparationRequest>
{
    public BatchUpdateSeparationValidator()
    {
        RuleFor(x => x.Updates)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class UpdateSeparationItemValidator : Validator<UpdateSeparationItem>
{
    public UpdateSeparationItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header is required.");

        RuleFor(x => x.SeparationType).IsInEnum().WithMessage("Invalid separation type.");

        RuleFor(x => x.Reason)
            .MaximumLength(1024).WithMessage("Reason cannot exceed 1024 characters.");

        RuleFor(x => x.NoticeDate)
            .LessThanOrEqualTo(x => x.LastWorkingDay)
            .When(x => x.NoticeDate.HasValue)
            .WithMessage("Notice date cannot be after the last working day.");
    }
}

public class BatchUpdateSeparationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<BatchUpdateSeparationRequest, BatchOperationResponse, BatchUpdateSeparationMapper>
{
    public override void Configure()
    {
        Patch("separations/batch");
        Group<CoreHRGroup>();
        Definition.RequirePermission(SeparationAccess.ManagementPermission);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(BatchUpdateSeparationRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Updates.Count };
        var itemValidator = new UpdateSeparationItemValidator();
        var ids = req.Updates.Select(u => u.Id).ToList();

        var separations = await dbContext.EmployeeSeparations.Managed(currentUser)
                                         .Include(s => s.Employee)
                                         .Where(s => ids.Contains(s.Id))
                                         .ToListAsync(ct);

        for (var i = 0; i < req.Updates.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Updates[i];

            var valResult = await itemValidator.ValidateAsync(update, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var separation = separations.FirstOrDefault(s => s.Id == update.Id);

            if (separation == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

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

            Map.UpdateEntity(update, separation);
            separation.UpdatedById = currentUser.EmployeeId;

            // Keep Employee synced
            if (separation.Employee.Status == EmployeeStatus.Separated)
                separation.Employee.ExitDate = update.LastWorkingDay;

            dbContext.Entry(separation).Property(s => s.xmin).OriginalValue = xmin;

            if (await itemSavepoint.SaveAsync(ct))
            {
                response.Successful.Add(
                    new()
                    {
                        Index = i, Id = separation.Id, Status = 200,
                        ConcurrencyToken = separation.xmin.ToString()
                    });
            }
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class
    BatchUpdateSeparationMapper : Mapper<BatchUpdateSeparationRequest, BatchOperationResponse, EmployeeSeparation>
{
    public void UpdateEntity(UpdateSeparationItem update, EmployeeSeparation separation)
    {
        separation.SeparationType = update.SeparationType;
        separation.NoticeDate = update.NoticeDate;
        separation.LastWorkingDay = update.LastWorkingDay;
        separation.Reason = update.Reason;
        separation.Pf = update.Pf;
        separation.SettlementDone = update.SettlementDone;
        separation.SettlementDate = update.SettlementDate;
    }
}