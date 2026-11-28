using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Onboarding;

[Flags]
public enum CandidateFileFormats
{
    Image = 1,
    Pdf = 2
}

public enum OnboardingTemplateType
{
    OfferLetter,
    JoiningLetter
}

public enum CandidateStatus
{
    Draft,
    OfferSent,
    OfferAccepted,
    DetailsSubmitted,
    UnderReview,
    DocumentsVerified,
    JoiningLetterSent,
    OfferRevoked,
    Onboarded
}

public enum CandidateDocumentStatus
{
    Pending,
    Verified,
    Rejected
}

public enum OnboardingDispatchKind
{
    Offer,
    Joining,
    PortalLink,
    ClerkInvitation
}

public enum ConversionStatus
{
    None,
    Pending,
    Failed,
    Completed
}

public class BranchDocumentRequirement : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsMandatory { get; set; } = true;
    public CandidateFileFormats AllowedFileTypes { get; set; } = CandidateFileFormats.Image | CandidateFileFormats.Pdf;
    public int MaxFileSizeMb { get; set; } = 10;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}

public class OnboardingTemplate : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Name { get; set; } = "";
    public OnboardingTemplateType Type { get; set; }
    public string SubjectTemplate { get; set; } = "";
    public string BodyTemplate { get; set; } = "";
    public bool IsDefault { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}

public sealed class CandidateDetails
{
    public DateOnly? DateOfBirth { get; set; }
    public string Gender { get; set; } = "";
    public string MaritalStatus { get; set; } = "";
    public string EmergencyContactName { get; set; } = "";
    public string EmergencyContactPhone { get; set; } = "";
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string Country { get; set; } = "";
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string BankRoutingCode { get; set; } = "";
    public string NationalTaxId { get; set; } = "";
}

public sealed record CandidateRole(Guid RoleId, Guid? BranchId, Guid? DepartmentId, bool DirectReportsOnly);

public sealed record CandidateSupervisor(Guid SupervisorId, SupervisorType Type);

public sealed record OfferComponent(Guid ComponentId,
                                    PayslipLineItemType ComponentType,
                                    ComponentValueType CalculationType,
                                    decimal Value);

public sealed record OfferSalaryLine(Guid? ComponentId,
                                     string Name,
                                     string Category,
                                     ComponentValueType CalculationType,
                                     decimal Value,
                                     decimal Monthly,
                                     decimal Annual);

public sealed class OfferSalarySnapshot
{
    public decimal AnnualCtc { get; set; }
    public decimal? MonthlyGross { get; set; }
    public List<OfferSalaryLine> Lines { get; set; } = [];
}

public sealed record FrozenRequirement(Guid Id,
                                       string Name,
                                       bool IsMandatory,
                                       CandidateFileFormats AllowedFileTypes,
                                       int MaxFileSizeMb);

public sealed class CandidateHandoff
{
    public CandidateDetails Details { get; set; } = new();
    public OfferSalarySnapshot Salary { get; set; } = new();
    public List<Guid> VerifiedFileIds { get; set; } = [];
    public List<FrozenRequirement> Requirements { get; set; } = [];
}

public class CandidateOnboarding : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Guid? DesignationId { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? WorkWeekProfileId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public CandidateDetails Details { get; set; } = new();
    public decimal OfferedAnnualCtc { get; set; }
    public List<OfferComponent> SalaryComponents { get; set; } = [];
    public List<OfferSalaryLine> AdditionalSalaryLines { get; set; } = [];
    public OfferSalarySnapshot SalaryBreakdown { get; set; } = new();
    public DateOnly ProposedJoiningDate { get; set; }
    public Guid? OfferTemplateId { get; set; }
    public Guid? JoiningTemplateId { get; set; }
    public List<CandidateRole> RoleAssignments { get; set; } = [];
    public List<CandidateSupervisor> Supervisors { get; set; } = [];
    public string? CustomEmployeeCode { get; set; }
    public string? MagicTokenHash { get; set; }
    public DateTime? TokenExpiresAt { get; set; }
    public DateTime? LastAccessedAt { get; set; }
    public CandidateStatus Status { get; set; }
    public DateTime? OfferSentAt { get; set; }
    public DateTime? OfferAcceptedAt { get; set; }
    public DateTime? OfferRevokedAt { get; set; }
    public string? RevokeReason { get; set; }
    public DateTime? DetailsSubmittedAt { get; set; }
    public DateTime? JoiningLetterSentAt { get; set; }
    public DateTime? OnboardedAt { get; set; }
    public Guid? ConvertedEmployeeId { get; set; }
    public Guid? InvitationId { get; set; }
    public ConversionStatus ConversionStatus { get; set; }
    public CandidateHandoff? Handoff { get; set; }
    public Guid CreatedById { get; set; }
    public Guid CreatedByUserId { get; set; }
    public ICollection<CandidateDocument> Documents { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
}

public class CandidateDocument : BaseEntity, ICanSoftDelete
{
    public Guid CandidateOnboardingId { get; set; }
    public CandidateOnboarding CandidateOnboarding { get; set; } = null!;
    public Guid RequirementId { get; set; }
    public Guid FileId { get; set; }
    public File File { get; set; } = null!;
    public bool IsCurrent { get; set; } = true;
    public CandidateDocumentStatus Status { get; set; }
    public string? RejectionReason { get; set; }
    public Guid? VerifiedById { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class OnboardingDispatch : BaseEntity
{
    public Guid CandidateOnboardingId { get; set; }

    public OnboardingDispatchKind Kind { get; set; }

    // Contains rendered letters/portal links; encrypted with ASP.NET Data Protection.
    public string ProtectedPayload { get; set; } = "";
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? LastError { get; set; }
    public Guid OrganizationId { get; set; }
}

// Activity is separate so reads never invalidate the aggregate's xmin.
public class CandidatePortalActivity : BaseEntity
{
    public Guid CandidateOnboardingId { get; set; }
    public DateTime LastAccessedAt { get; set; }
    public Guid OrganizationId { get; set; }
}