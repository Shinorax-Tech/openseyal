using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Features.Files.Attachments;

[BatchLimits(500)]
public class BatchVerifyDocumentRequest
{
    public List<BatchVerifyDocumentItem> Items { get; set; } = [];
}

public class BatchVerifyDocumentItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public VerificationStatus Status { get; set; }
    public string? VerificationNotes { get; set; }
}

public class BatchVerifyDocumentValidator : Validator<BatchVerifyDocumentRequest>
{
    public BatchVerifyDocumentValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchVerifyDocumentItemValidator : Validator<BatchVerifyDocumentItem>
{
    public BatchVerifyDocumentItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header is required.");

        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Invalid verification status.")
            .NotEqual(VerificationStatus.Unverified)
            .WithMessage("Cannot explicitly set status to Unverified.");

        RuleFor(x => x.VerificationNotes)
            .NotEmpty().When(x => x.Status == VerificationStatus.Rejected)
            .WithMessage("Notes are required when rejecting a document.")
            .MaximumLength(1024).WithMessage("Notes cannot exceed 1024 characters.");
    }
}

public class BatchVerifyDocumentEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser,
                                         VerifyDocumentItemMapper mapper,
                                         TimeProvider timeProvider)
    : Endpoint<BatchVerifyDocumentRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Patch("attachments/batch/verify");
        Group<FileGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(BatchVerifyDocumentRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchVerifyDocumentItemValidator();
        var ids = req.Items.Select(u => u.Id).ToList();

        var files = await dbContext.Files.ScopeFiles(dbContext, currentUser, true)
                                   .Where(f => ids.Contains(f.Id)).ToListAsync(ct);

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Items[i];

            var valResult = await itemValidator.ValidateAsync(update, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var file = files.FirstOrDefault(f => f.Id == update.Id);

            if (file == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            var denial = FileActionAccess.VerificationDenial(
                new FileActionState { InMutationScope = true }.WithFile(file),
                currentUser,
                update.Status,
                HttpContext.User);

            if (denial != null)
            {
                var field = denial.Code == FileActionDenialCode.FilePurposeNotVerifiable ? "Purpose" : "Status";
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = denial.Status,
                        Errors = new() { [field] = [denial.BatchMessage ?? denial.Message] }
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

            mapper.UpdateEntity(update, file, currentUser.EmployeeId, timeProvider.GetUtcNow().UtcDateTime);

            dbContext.Entry(file).Property(f => f.xmin).OriginalValue = xmin;

            if (await itemSavepoint.SaveAsync(ct))
            {
                response.Successful.Add(
                    new()
                    {
                        Index = i, Id = file.Id, Status = 200,
                        ConcurrencyToken = file.xmin.ToString()
                    });
            }
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class VerifyDocumentItemMapper : Mapper<BatchVerifyDocumentItem, object, File>
{
    public File UpdateEntity(BatchVerifyDocumentItem r, File e, Guid? employeeId, DateTime verifiedAt)
    {
        e.VerificationStatus = r.Status;
        e.VerificationNotes = r.VerificationNotes;
        e.VerifiedById = employeeId;
        e.VerifiedAt = verifiedAt;

        return e;
    }
}