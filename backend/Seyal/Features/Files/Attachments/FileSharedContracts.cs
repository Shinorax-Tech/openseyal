using Seyal.Domain.Enums;

namespace Seyal.Features.Files.Attachments;

[ApiResource("Files")]
public class FileResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? RequirementId { get; set; }
    public string? RequirementName { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string? EmployeeName { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public Guid? UploadedById { get; set; }
    public Guid? UploadedByCandidateId { get; set; }
    public string? UploadedByName { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public FileType FileType { get; set; }
    public FilePurpose Purpose { get; set; }
    public DateOnly? ExpiryDate { get; set; }

    // Verification Fields
    public VerificationStatus VerificationStatus { get; set; }
    public Guid? VerifiedById { get; set; }
    public string? VerifiedByName { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? VerificationNotes { get; set; }

    [ApiField(Ignore = true)]
    public bool CanVerify { get; set; }

    [ApiField(Ignore = true)]
    public bool CanReject { get; set; }

    [ApiField(Ignore = true)]
    public bool CanDelete { get; set; }

    [ApiField(Ignore = true)]
    public FileActionDenialCode? VerifyDenialReason { get; set; }

    [ApiField(Ignore = true)]
    public FileActionDenialCode? RejectDenialReason { get; set; }

    [ApiField(Ignore = true)]
    public FileActionDenialCode? DeleteDenialReason { get; set; }

    public DateTime CreatedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class FileDownloadUrlResponse
{
    public string Url { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}