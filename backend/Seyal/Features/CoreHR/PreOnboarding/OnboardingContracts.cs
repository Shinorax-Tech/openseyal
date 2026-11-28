using System.Linq.Expressions;
using System.Text.Json;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.CoreHR.Invitations;

namespace Seyal.Features.CoreHR.PreOnboarding;

public class OnboardingIdRequest
{
    public Guid Id { get; set; }
}

public class OnboardingMutationRequest : OnboardingIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

public class OnboardingListRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class RequirementInput
{
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsMandatory { get; set; } = true;
    public CandidateFileFormats AllowedFileTypes { get; set; } = CandidateFileFormats.Image | CandidateFileFormats.Pdf;
    public int MaxFileSizeMb { get; set; } = 10;
}

public class UpdateRequirementRequest : RequirementInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

[ApiResource("BranchDocumentRequirements")]
public class RequirementResponse : RequirementInput
{
    public static readonly Expression<Func<BranchDocumentRequirement, RequirementResponse>> Projection = x => new()
    {
        Id = x.Id, BranchId = x.BranchId, Name = x.Name, Description = x.Description,
        IsMandatory = x.IsMandatory, AllowedFileTypes = x.AllowedFileTypes, MaxFileSizeMb = x.MaxFileSizeMb,
        DeletedAt = x.DeletedAt, ConcurrencyToken = x.xmin.ToString()
    };

    public Guid Id { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";
}

public class LetterTemplateInput
{
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
    public OnboardingTemplateType Type { get; set; }
    public string SubjectTemplate { get; set; } = "";
    public string BodyTemplate { get; set; } = "";
    public bool IsDefault { get; set; }
}

public class UpdateLetterTemplateRequest : LetterTemplateInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

[ApiResource("OnboardingTemplates")]
public class LetterTemplateResponse : LetterTemplateInput
{
    public static readonly Expression<Func<OnboardingTemplate, LetterTemplateResponse>> Projection = x => new()
    {
        Id = x.Id, BranchId = x.BranchId, Name = x.Name, Type = x.Type, SubjectTemplate = x.SubjectTemplate,
        BodyTemplate = x.BodyTemplate, IsDefault = x.IsDefault, DeletedAt = x.DeletedAt,
        ConcurrencyToken = x.xmin.ToString()
    };

    public Guid Id { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";
}

public class CandidateInput
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public InitialAssignmentInput InitialAssignment { get; set; } = null!;
    public DateOnly ProposedJoiningDate { get; set; }
    public decimal OfferedAnnualCtc { get; set; }

    public List<OfferComponent> SalaryComponents { get; set; } = [];

    // Optional manual monthly earnings, deductions and employer contributions; no payroll catalog required.
    public List<OfferSalaryLine> AdditionalSalaryLines { get; set; } = [];
    public Guid? OfferTemplateId { get; set; }
    public Guid? JoiningTemplateId { get; set; }
    public List<CandidateRole> RoleAssignments { get; set; } = [];
    public List<CandidateSupervisor> Supervisors { get; set; } = [];
    public string? CustomEmployeeCode { get; set; }
}

public class UpdateCandidateRequest : CandidateInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

[ApiResource("CandidateOnboardings")]
public class CandidateSummaryResponse
{
    public static readonly Expression<Func<CandidateOnboarding, CandidateSummaryResponse>> Projection = x => new()
    {
        Id = x.Id, FirstName = x.FirstName, LastName = x.LastName, Email = x.Email, BranchId = x.BranchId,
        DepartmentId = x.DepartmentId, Status = x.Status, ConversionStatus = x.ConversionStatus,
        ProposedJoiningDate = x.ProposedJoiningDate, DeletedAt = x.DeletedAt, ConcurrencyToken = x.xmin.ToString()
    };

    public Guid Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public CandidateStatus Status { get; set; }
    public ConversionStatus ConversionStatus { get; set; }
    public DateOnly ProposedJoiningDate { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";
}

public sealed record CandidateDocumentResponse(Guid Id,
                                               Guid RequirementId,
                                               string? RequirementName,
                                               Guid FileId,
                                               string Name,
                                               CandidateDocumentStatus Status,
                                               string? RejectionReason,
                                               Guid? VerifiedById,
                                               DateTime? VerifiedAt,
                                               bool IsCurrent,
                                               DateTime? DeletedAt,
                                               string ConcurrencyToken);

public sealed record CandidateRequirementResponse(RequirementResponse Requirement,
                                                  CandidateDocumentResponse? Document,
                                                  bool CanUpload = false);

public sealed record DispatchResponse(Guid Id,
                                      OnboardingDispatchKind Kind,
                                      int Attempts,
                                      DateTime? CompletedAt,
                                      string? LastError);

public sealed class CandidateDetailResponse
{
    public Guid Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string BranchName { get; set; } = "";
    public InitialAssignmentInput InitialAssignment { get; set; } = null!;
    public List<CandidateRole> RoleAssignments { get; set; } = [];
    public List<CandidateSupervisor> Supervisors { get; set; } = [];
    public string? CustomEmployeeCode { get; set; }
    public CandidateDetails Details { get; set; } = new();
    public OfferSalarySnapshot SalaryBreakdown { get; set; } = new();
    public decimal OfferedAnnualCtc { get; set; }
    public DateOnly ProposedJoiningDate { get; set; }
    public Guid? OfferTemplateId { get; set; }
    public Guid? JoiningTemplateId { get; set; }
    public CandidateStatus Status { get; set; }
    public ConversionStatus ConversionStatus { get; set; }

    public string[] RequiredDetailFields { get; set; } = typeof(CandidateDetails).GetProperties()
        .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name)).ToArray();

    public bool CanEditDetails { get; set; }
    public bool MandatoryDocumentsVerified { get; set; }
    public DateTime? TokenExpiresAt { get; set; }
    public DateTime? LastAccessedAt { get; set; }
    public DateTime? OfferSentAt { get; set; }
    public DateTime? OfferAcceptedAt { get; set; }
    public DateTime? OfferRevokedAt { get; set; }
    public string? RevokeReason { get; set; }
    public DateTime? DetailsSubmittedAt { get; set; }
    public DateTime? JoiningLetterSentAt { get; set; }
    public DateTime? OnboardedAt { get; set; }
    public Guid? InvitationId { get; set; }
    public Guid? ConvertedEmployeeId { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = "";

    public List<CandidateRequirementResponse> Requirements { get; set; } = [];
    public List<CandidateDocumentResponse> Documents { get; set; } = [];
    public List<DispatchResponse> Dispatches { get; set; } = [];
}

public sealed record PortalLinkResponse(string Url, DateTime ExpiresAt, string ConcurrencyToken);

public sealed record LetterPreviewResponse(string Subject, string Body);

public sealed record ConversionResponse(Guid CandidateId,
                                        Guid InvitationId,
                                        ConversionStatus Status,
                                        string ConcurrencyToken);