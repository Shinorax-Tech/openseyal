using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Storage;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class CandidatePortalService(AppDbContext db,
                                           OnboardingStore store,
                                           TimeProvider clock,
                                           IStorageService storage,
                                           ILogger<CandidatePortalService> logger)
{
    public void Audit(CandidateOnboarding c, string action)
        => db.AuditLogs.Add(
            new()
            {
                OrganizationId = c.OrganizationId, EntityType = nameof(CandidateOnboarding), EntityId = c.Id.ToString(),
                ActionType = AuditActionType.Updated, Summary = action, Changes = "{}"
            });

    public async Task<CandidateOnboarding> LoadAsync(HttpContext context, string? ifMatch, CancellationToken ct)
    {
        var identity = CandidatePortalAccess.Identity(context);
        var c = await store.LoadAsync(identity.CandidateId, ifMatch, ct, true);

        // Recheck after locking: a refresh/revocation may have committed after middleware authentication.
        if (c.MagicTokenHash != identity.TokenHash ||
            c.TokenExpiresAt <= clock.GetUtcNow().UtcDateTime ||
            c.Status is CandidateStatus.OfferRevoked or CandidateStatus.Onboarded ||
            c.ConversionStatus != ConversionStatus.None)
            throw new ApiException(401, "Invalid or expired candidate link.");

        if (ifMatch != null)
            await store.ReconcileAsync(c, ct);

        return c;
    }

    public async Task SubmitAsync(CandidateOnboarding c, CancellationToken ct)
    {
        OnboardingStore.RequireEditable(c);
        OnboardingStore.ValidateDetails(c.Details, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), true);
        var requirements = await store.RequirementsAsync(c, ct);
        var documents = await db.CandidateDocuments.Include(x => x.File)
                                .Where(x => x.CandidateOnboardingId == c.Id && x.IsCurrent).ToListAsync(ct);

        if (requirements.Where(x => x.IsMandatory).Any(r
                => !documents.Any(d => OnboardingStore.Matches(d, r) && d.Status != CandidateDocumentStatus.Rejected)))
        {
            throw new ApiException(
                400,
                "Upload each mandatory document, replacing rejected or incompatible files, before submitting.");
        }

        c.DetailsSubmittedAt = clock.GetUtcNow().UtcDateTime;
        c.Status = CandidateStatus.DetailsSubmitted;
        await store.ReconcileAsync(c, ct);
    }

    public async Task CleanupUploadAsync(string key)
    {
        try { await storage.DeletePrivateAsync(key, CancellationToken.None); }
        catch (Exception ex) { logger.LogError("Candidate upload cleanup failed with {ErrorType}", ex.GetType().Name); }
    }

    public async Task<string> UploadAsync(CandidateOnboarding c,
                                          Guid requirementId,
                                          IFormFile file,
                                          CancellationToken ct)
    {
        var rejectedReplacement = await db.CandidateDocuments.AnyAsync(
                                      x => x.CandidateOnboardingId == c.Id &&
                                           x.RequirementId == requirementId &&
                                           x.IsCurrent &&
                                           x.Status == CandidateDocumentStatus.Rejected,
                                      ct);

        if (!OnboardingStore.CanEdit(c) &&
            !(c.ConversionStatus == ConversionStatus.None &&
              rejectedReplacement &&
              c.Status is CandidateStatus.DocumentsVerified or CandidateStatus.JoiningLetterSent))
            throw new ApiException(409, "Document collection is not open for this requirement.");

        var requirement = (await store.RequirementsAsync(c, ct)).SingleOrDefault(x => x.Id == requirementId) ??
                          throw new ApiException(400, "Requirement is not applicable to this candidate.");
        var type = await BranchDocumentRules.ValidateFileAsync(file, requirement, ct);
        var key =
            $"private/organizations/{c.OrganizationId}/candidates/{c.Id}/{Guid.CreateVersion7():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using var content = file.OpenReadStream();
        await storage.UploadPrivateAsync(key, content, file.ContentType, ct);

        try
        {
            var previous = await db.CandidateDocuments
                                   .Where(x => x.CandidateOnboardingId == c.Id &&
                                               x.RequirementId == requirementId &&
                                               x.IsCurrent).SingleOrDefaultAsync(ct);

            if (previous != null)
            {
                previous.IsCurrent = false;
                await db.SaveChangesAsync(ct); // Release the filtered unique slot before inserting its replacement.
            }
            var record = new File
            {
                OrganizationId = c.OrganizationId, UploadedByCandidateId = c.Id, BranchId = c.BranchId,
                RequirementId = requirement.Id, RequirementName = requirement.Name,
                BranchName = await db.Branches.Where(x => x.Id == c.BranchId).Select(x => x.Name).SingleAsync(ct),
                Name = Path.GetFileName(file.FileName), ContentType = file.ContentType, SizeInBytes = file.Length,
                FileType = type, Purpose = FilePurpose.Document, ObjectKey = key
            };
            db.Files.Add(record);
            db.CandidateDocuments.Add(
                new()
                {
                    OrganizationId = c.OrganizationId, CandidateOnboardingId = c.Id, RequirementId = requirementId,
                    FileId = record.Id, File = record
                });
            if (c.DetailsSubmittedAt.HasValue)
                c.Status = CandidateStatus.UnderReview;
            store.Touch(c);
            await db.SaveChangesAsync(ct);

            return key;
        }
        catch
        {
            await CleanupUploadAsync(key);

            throw;
        }
    }
}