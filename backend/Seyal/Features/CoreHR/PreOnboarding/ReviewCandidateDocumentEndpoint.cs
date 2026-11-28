using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class ReviewCandidateDocumentRequest : OnboardingMutationRequest
{
    public Guid DocumentId { get; set; }
    public CandidateDocumentStatus Status { get; set; }
    public string? Note { get; set; }
}

public sealed class ReviewCandidateDocumentEndpoint(AppDbContext db,
                                                    OnboardingStore store,
                                                    ICurrentUserService user,
                                                    TimeProvider clock)
    : Endpoint<ReviewCandidateDocumentRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/documents/{documentId}/review");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(ReviewCandidateDocumentRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);

        if (c.ConversionStatus != ConversionStatus.None)
        {
            throw new ApiException(
                409,
                "Candidate documents are frozen because conversion has started; inspect the existing invitation dispatch.");
        }

        await store.ReconcileAsync(c, ct);

        if (c.DetailsSubmittedAt == null ||
            c.Status is not (CandidateStatus.DetailsSubmitted or
                             CandidateStatus.UnderReview or
                             CandidateStatus.DocumentsVerified or
                             CandidateStatus.JoiningLetterSent))
            throw new ApiException(409, "Candidate documents are not available for review.");

        if (req.Status is not (CandidateDocumentStatus.Verified or CandidateDocumentStatus.Rejected) ||
            req.Note?.Length > 1024 ||
            (req.Status == CandidateDocumentStatus.Rejected && string.IsNullOrWhiteSpace(req.Note)))
        {
            throw new ApiException(
                400,
                "Choose Verified or Rejected and include a specific rejection note (up to 1,024 characters).");
        }

        var d = await db.CandidateDocuments.Include(x => x.File).SingleOrDefaultAsync(
                    x => x.Id == req.DocumentId && x.CandidateOnboardingId == c.Id && x.IsCurrent,
                    ct) ??
                throw new ApiException(404, "Current document not found.");
        var requirement = (await store.RequirementsAsync(c, ct)).SingleOrDefault(x => x.Id == d.RequirementId);

        if (requirement == null || !OnboardingStore.Matches(d, requirement))
            throw new ApiException(409, "The document no longer satisfies the current requirement.");

        d.Status = req.Status;
        d.RejectionReason = req.Status == CandidateDocumentStatus.Rejected ? req.Note!.Trim() : null;
        d.VerifiedById = user.EmployeeId;
        d.VerifiedAt = clock.GetUtcNow().UtcDateTime;
        d.File.VerificationStatus = req.Status == CandidateDocumentStatus.Verified
                                        ? VerificationStatus.Verified
                                        : VerificationStatus.Rejected;
        d.File.VerifiedById = user.EmployeeId;
        d.File.VerifiedAt = d.VerifiedAt;
        d.File.VerificationNotes = req.Note;
        c.Status = CandidateStatus.UnderReview;
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await store.ReconcileAsync(c, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}