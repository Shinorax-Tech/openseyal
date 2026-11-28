using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class File : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Guid? RequirementId { get; set; }
    public string? RequirementName { get; set; }

    public string? BranchName { get; set; }

    // The actor who uploaded the file
    public Guid? UploadedById { get; set; }

    public string Name { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public FileType FileType { get; set; } = FileType.Image;

    /// <summary>
    /// Stores the S3 Object Key, not a raw public URL.
    /// Presigned URLs will be generated dynamically by the API.
    /// </summary>
    public string ObjectKey { get; set; } = string.Empty;

    public FilePurpose Purpose { get; set; }
    public DateOnly? ExpiryDate { get; set; }

    // Document Verification Tracking
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Unverified;
    public Guid? VerifiedById { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public string? VerificationNotes { get; set; }

    // Navigations
    public Organization Organization { get; set; } = null!;
    public Employee? Employee { get; set; }
    public Employee? UploadedBy { get; set; }
    public Guid? UploadedByCandidateId { get; set; }
    public Employee? VerifiedBy { get; set; }

    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }

    // The subject of the file (who it belongs to)
    public Guid? EmployeeId { get; set; }
    public Guid? BranchId { get; set; }
}