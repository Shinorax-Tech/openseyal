using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Features.Files.Attachments;

public class VerifyDocumentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public VerificationStatus Status { get; set; }
    public string? VerificationNotes { get; set; }
}

public class VerifyDocumentValidator : Validator<VerifyDocumentRequest>
{
    public VerifyDocumentValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum().WithMessage("Invalid verification status.")
            .NotEqual(VerificationStatus.Unverified)
            .WithMessage("Cannot explicitly set status to Unverified. Choose Verified or Rejected.");

        RuleFor(x => x.VerificationNotes)
            .NotEmpty().When(x => x.Status == VerificationStatus.Rejected)
            .WithMessage("Notes are required when rejecting a document.")
            .MaximumLength(1024).WithMessage("Notes cannot exceed 1024 characters.");
    }
}

public class VerifyDocumentEndpoint(AppDbContext dbContext,
                                    ICurrentUserService currentUser,
                                    TimeProvider timeProvider)
    : Endpoint<VerifyDocumentRequest, FileResponse, VerifyDocumentMapper>
{
    public override void Configure()
    {
        Patch("attachments/{id}/verify");
        Group<FileGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(VerifyDocumentRequest req, CancellationToken ct)
    {
        var file = await dbContext.Files.ScopeFiles(dbContext, currentUser, true)
                                  .Include(f => f.Employee).ThenInclude(e => e!.User)
                                  .Include(f => f.Employee).ThenInclude(e => e!.Branch)
                                  .Include(f => f.Employee).ThenInclude(e => e!.Department)
                                  .Include(f => f.UploadedBy).ThenInclude(e => e!.User)
                                  .Include(f => f.VerifiedBy).ThenInclude(e => e!.User)
                                  .FirstOrDefaultAsync(f => f.Id == req.Id, ct);

        if (file == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var denial = FileActionAccess.VerificationDenial(
            new FileActionState { InMutationScope = true }.WithFile(file),
            currentUser,
            req.Status,
            HttpContext.User);

        if (denial != null)
            throw new ApiException(denial.Status, denial.Message);

        dbContext.RequireVersion(file, req.IfMatch);

        // Apply Transition
        Map.UpdateEntity(req, file, currentUser.EmployeeId, timeProvider.GetUtcNow().UtcDateTime);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(file);
        await FileActionAccess.PopulateAsync(dbContext, currentUser, [response], ct, HttpContext.User);
        await Send.OkAsync(response, ct);
    }
}

public sealed class VerifyDocumentMapper : Mapper<VerifyDocumentRequest, FileResponse, File>
{
    public File UpdateEntity(VerifyDocumentRequest r, File e, Guid? employeeId, DateTime verifiedAt)
    {
        e.VerificationStatus = r.Status;
        e.VerificationNotes = r.VerificationNotes;
        e.VerifiedById = employeeId;
        e.VerifiedAt = verifiedAt;

        return e;
    }

    public override FileResponse FromEntity(File e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id, RequirementId = e.RequirementId, RequirementName = e.RequirementName,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee?.EmployeeCode,
            EmployeeName = e.Employee?.User is { } employeeUser
                               ? employeeUser.FirstName + " " + employeeUser.LastName
                               : null,
            BranchId = e.Employee?.BranchId,
            BranchName = e.Employee?.Branch?.Name,
            DepartmentId = e.Employee?.DepartmentId,
            DepartmentName = e.Employee?.Department?.Name,
            UploadedById = e.UploadedById,
            UploadedByCandidateId = e.UploadedByCandidateId,
            UploadedByName = e.UploadedBy?.User is { } uploaderUser
                                 ? uploaderUser.FirstName + " " + uploaderUser.LastName
                                 : null,
            Name = e.Name,
            ContentType = e.ContentType,
            SizeInBytes = e.SizeInBytes,
            FileType = e.FileType,
            Purpose = e.Purpose,
            ExpiryDate = e.ExpiryDate,
            VerificationStatus = e.VerificationStatus,
            VerifiedById = e.VerifiedById,
            VerifiedByName = e.VerifiedBy?.User is { } verifiedByUser
                                 ? verifiedByUser.FirstName + " " + verifiedByUser.LastName
                                 : null,
            VerifiedAt = e.VerifiedAt,
            VerificationNotes = e.VerificationNotes,
            CreatedAt = e.CreatedAt,
            ConcurrencyToken = e.xmin.ToString()
        };
}