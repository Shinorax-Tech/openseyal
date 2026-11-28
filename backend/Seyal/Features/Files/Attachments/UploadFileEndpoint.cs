using System.Globalization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Features.Files.Attachments;

public class UploadFileRequest
{
    public Guid? EmployeeId { get; set; }
    public Guid? RequirementId { get; set; }

    [FastEndpoints.FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public FilePurpose Purpose { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public IFormFile File { get; set; } = null!;
}

public class UploadFileValidator : Validator<UploadFileRequest>
{
    private const long MaxFileSize = 20 * 1024 * 1024; // 20 MB

    public UploadFileValidator()
    {
        RuleFor(x => x.Purpose).IsInEnum().WithMessage("Invalid file purpose.");

        RuleFor(x => x.File)
            .NotNull().WithMessage("A file is required.")
            .Must(f => f is { Length: <= MaxFileSize }).WithMessage("File size cannot exceed 20 MB.")
            .Must(BeSupportedFileType).WithMessage("Unsupported file type. Allowed: Images, PDF, Video, Audio.");
    }

    private static bool BeSupportedFileType(IFormFile? file)
    {
        if (file == null)
            return false;

        var type = file.ContentType.ToLower(CultureInfo.InvariantCulture);

        return type.StartsWith("image/") ||
               type.StartsWith("video/") ||
               type.StartsWith("audio/") ||
               type == "application/pdf";
    }
}

public class UploadFileEndpoint(AppDbContext dbContext,
                                ICurrentUserService currentUser,
                                IStorageService storageService,
                                IEmployeeAssignmentService employeeAssignmentService,
                                ILogger<UploadFileEndpoint> logger)
    : Endpoint<UploadFileRequest, FileResponse, UploadFileMapper>
{
    public override void Configure()
    {
        Post("attachments");
        Group<FileGroup>();
        AllowFileUploads();
        Description(x => x.WithMetadata(new RequestSizeLimitAttribute(21 * 1024 * 1024)));
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UploadFileRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var uploaderEmployeeId = currentUser.EmployeeId!.Value;

        var targetEmployeeId = req.EmployeeId ?? uploaderEmployeeId;

        if (targetEmployeeId != uploaderEmployeeId)
        {
            if (!HttpContext.User.HasClaim("permissions", AppPermissions.EmployeesManage))
                throw new ApiException(403, "Employee management permission is required.");
            if (!await dbContext.Employees.AuthorizeScope(currentUser, AppPermissions.EmployeesManage)
                                .AnyAsync(e => e.Id == targetEmployeeId, ct))
                throw new ApiException(404, "Employee not found.");
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);
        var assignment = await employeeAssignmentService.ResolveForOnboardingAsync(
                             organizationId,
                             targetEmployeeId,
                             currentUser.ScopeDate,
                             ct);

        if (assignment == null)
            throw new ApiException(409, "A branch assignment is required to upload employee documents.");

        BranchDocumentRequirement? requirement = null;
        File? previous = null;
        var fileType = DetermineFileType(req.File.ContentType);

        if (req.RequirementId.HasValue)
        {
            if (!DocumentPurposes.EmployeeDocuments.Contains(req.Purpose))
                throw new ApiException(400, "Requirements apply only to employee documents.");

            requirement = (await BranchDocumentRules.ResolveAsync(dbContext, assignment.BranchId, ct))
                          .SingleOrDefault(r => r.Id == req.RequirementId) ??
                          throw new ApiException(400, "Requirement is not applicable to this employee's branch.");
            fileType = await BranchDocumentRules.ValidateFileAsync(req.File, requirement, ct);
            previous = await dbContext.Files.SingleOrDefaultAsync(
                           f => f.EmployeeId == targetEmployeeId &&
                                f.RequirementId == req.RequirementId,
                           ct);

            if (previous != null)
            {
                OnboardingStore.CheckVersion(previous, req.IfMatch ?? "");
                dbContext.RequireVersion(previous, req.IfMatch!);

                if (previous.VerificationStatus != VerificationStatus.Rejected)
                    throw new ApiException(409, "Only rejected requirement documents may be replaced.");
            }
        }

        var ext = Path.GetExtension(req.File.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext))
            ext = ".bin";
        var purposeFolder = req.Purpose.ToString().ToLowerInvariant();
        var key =
            $"private/organizations/{organizationId}/employees/{targetEmployeeId}/{purposeFolder}/{Guid.NewGuid():N}{ext}";

        await using var content = req.File.OpenReadStream();
        var fileKey = await storageService.UploadPrivateAsync(key, content, req.File.ContentType, ct);
        var fileRecord = Map.ToEntity(req, organizationId, targetEmployeeId, uploaderEmployeeId, fileType, fileKey);
        fileRecord.RequirementId = requirement?.Id;
        fileRecord.RequirementName = requirement?.Name;
        fileRecord.BranchId = assignment.BranchId;
        fileRecord.BranchName = assignment.Branch.Name;

        try
        {
            if (previous != null)
            {
                // Archive the rejected file and its review before releasing the unique requirement slot.
                dbContext.Files.Remove(previous);
                await dbContext.SaveChangesAsync(ct);
            }
            dbContext.Files.Add(fileRecord);
            await dbContext.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            try { await storageService.DeletePrivateAsync(fileKey, CancellationToken.None); }
            catch (Exception cleanupError)
            {
                logger.LogError("Employee document cleanup failed: {ErrorType}", cleanupError.GetType().Name);
            }

            throw;
        }

        var targetInfo = await dbContext.Employees
                                        .Where(e => e.Id == targetEmployeeId)
                                        .Select(e => new
                                        {
                                            Name = e.User.FirstName + " " + e.User.LastName,
                                            e.EmployeeCode,
                                            e.BranchId,
                                            BranchName = e.Branch != null ? e.Branch.Name : null,
                                            e.DepartmentId,
                                            DepartmentName = e.Department != null ? e.Department.Name : null
                                        })
                                        .FirstOrDefaultAsync(ct);
        var uploaderName = await dbContext.Employees.Where(e => e.Id == uploaderEmployeeId)
                                          .Select(e => e.User.FirstName + " " + e.User.LastName)
                                          .SingleAsync(ct);

        var response = Map.FromEntity(
            fileRecord,
            targetInfo?.Name,
            targetInfo?.EmployeeCode,
            fileRecord.BranchId,
            fileRecord.BranchName,
            targetInfo?.DepartmentId,
            targetInfo?.DepartmentName,
            uploaderName);
        await FileActionAccess.PopulateAsync(dbContext, currentUser, [response], ct, HttpContext.User);
        await Send.OkAsync(response, ct);
    }

    private static FileType DetermineFileType(string contentType)
    {
        var type = contentType.ToLower(CultureInfo.InvariantCulture);

        if (type.StartsWith("image/"))
            return FileType.Image;
        if (type.StartsWith("video/"))
            return FileType.Video;
        if (type.StartsWith("audio/"))
            return FileType.Audio;
        if (type == "application/pdf")
            return FileType.Pdf;

        return FileType.Image;
    }
}

public sealed class UploadFileMapper : Mapper<UploadFileRequest, FileResponse, File>
{
    public File ToEntity(UploadFileRequest r,
                         Guid organizationId,
                         Guid targetEmployeeId,
                         Guid uploaderEmployeeId,
                         FileType fileType,
                         string fileKey)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = targetEmployeeId,
            UploadedById = uploaderEmployeeId,
            Name = r.File.FileName,
            ContentType = r.File.ContentType,
            SizeInBytes = r.File.Length,
            FileType = fileType,
            Purpose = r.Purpose,
            ExpiryDate = r.ExpiryDate,
            ObjectKey = fileKey
        };

    public FileResponse FromEntity(File fileRecord,
                                   string? targetName,
                                   string? employeeCode = null,
                                   Guid? branchId = null,
                                   string? branchName = null,
                                   Guid? departmentId = null,
                                   string? departmentName = null,
                                   string? uploadedByName = null)
        => new()
        {
            DeletedAt = fileRecord.DeletedAt,
            Id = fileRecord.Id, RequirementId = fileRecord.RequirementId, RequirementName = fileRecord.RequirementName,
            EmployeeId = fileRecord.EmployeeId,
            EmployeeCode = employeeCode,
            EmployeeName = targetName,
            BranchId = branchId,
            BranchName = branchName,
            DepartmentId = departmentId,
            DepartmentName = departmentName,
            UploadedById = fileRecord.UploadedById,
            UploadedByCandidateId = fileRecord.UploadedByCandidateId,
            UploadedByName = uploadedByName,
            Name = fileRecord.Name,
            ContentType = fileRecord.ContentType,
            SizeInBytes = fileRecord.SizeInBytes,
            FileType = fileRecord.FileType,
            Purpose = fileRecord.Purpose,
            ExpiryDate = fileRecord.ExpiryDate,
            CreatedAt = fileRecord.CreatedAt,
            ConcurrencyToken = fileRecord.xmin.ToString()
        };
}