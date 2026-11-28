using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class CandidateLifecycleService(AppDbContext db,
                                              ICurrentUserService actor,
                                              OnboardingStore store,
                                              OfferSalaryService salary,
                                              OnboardingLetterService letters,
                                              CandidatePortalAccess access,
                                              OnboardingDispatchService dispatch,
                                              TimeProvider clock)
{
    public async Task SendOfferAsync(CandidateOnboarding c, int days, Guid? templateId, CancellationToken ct)
    {
        if (c.Status != CandidateStatus.Draft)
            throw new ApiException(409, "Only a draft offer can be sent.");

        c.SalaryBreakdown = await salary.CalculateAsync(c, ct);
        var template = await letters.ResolveAsync(
                           c,
                           OnboardingTemplateType.OfferLetter,
                           templateId ?? c.OfferTemplateId,
                           ct);
        c.OfferTemplateId = template.Id;
        var url = access.Generate(c, days);
        await dispatch.RefreshPendingLinksAsync(c, url, ct);
        dispatch.Stage(c, OnboardingDispatchKind.Offer, await letters.RenderAsync(c, template, url, ct));
        c.Status = CandidateStatus.OfferSent;
        c.OfferSentAt = clock.GetUtcNow().UtcDateTime;
    }

    public static void Accept(CandidateOnboarding c, DateTime now)
    {
        if (c.Status != CandidateStatus.OfferSent)
            throw new ApiException(409, "Only sent offers may be accepted.");

        c.Status = CandidateStatus.OfferAccepted;
        c.OfferAcceptedAt = now;
    }

    public static void Revoke(CandidateOnboarding c, string? reason, DateTime now)
    {
        if (c.Status is CandidateStatus.Draft or CandidateStatus.OfferRevoked or CandidateStatus.Onboarded ||
            c.ConversionStatus != ConversionStatus.None)
        {
            throw new ApiException(
                409,
                "This offer cannot be revoked; use invitation revocation after conversion.");
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 2000)
            throw new ApiException(400, "A revocation reason of up to 2,000 characters is required.");

        c.Status = CandidateStatus.OfferRevoked;
        c.OfferRevokedAt = now;
        c.RevokeReason = reason.Trim();
        c.MagicTokenHash = null;
        c.TokenExpiresAt = null;
    }

    public async Task SendJoiningAsync(CandidateOnboarding c, Guid? templateId, int days, CancellationToken ct)
    {
        if (c.ConversionStatus != ConversionStatus.None)
        {
            throw new ApiException(
                409,
                "Joining letters cannot be sent after conversion has started; inspect the existing invitation dispatch.");
        }

        await store.ReconcileAsync(c, ct);

        if (c.Status is not (CandidateStatus.DocumentsVerified or CandidateStatus.JoiningLetterSent) ||
            !await store.VerifiedAsync(c, ct))
            throw new ApiException(409, "All current mandatory documents must be verified.");

        var template = await letters.ResolveAsync(
                           c,
                           OnboardingTemplateType.JoiningLetter,
                           templateId ?? c.JoiningTemplateId,
                           ct);
        c.JoiningTemplateId = template.Id;
        var url = access.Generate(c, days);
        await dispatch.RefreshPendingLinksAsync(c, url, ct);
        dispatch.Stage(c, OnboardingDispatchKind.Joining, await letters.RenderAsync(c, template, url, ct));
        c.JoiningLetterSentAt = clock.GetUtcNow().UtcDateTime;
        c.Status = CandidateStatus.JoiningLetterSent;
    }

    public async Task ConvertAsync(CandidateOnboarding c, CancellationToken ct)
    {
        if (c.ConversionStatus != ConversionStatus.None)
            throw new ApiException(409, "Conversion already started; inspect the existing dispatch operation.");

        await store.ReconcileAsync(c, ct);

        if (c.Status is not (CandidateStatus.DocumentsVerified or CandidateStatus.JoiningLetterSent) ||
            !await store.VerifiedAsync(c, ct))
            throw new ApiException(409, "All current mandatory documents must be verified before conversion.");

        OnboardingStore.ValidateDetails(c.Details, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), true);
        var invitation = OnboardingStore.InvitationFor(c, actor.UserId!.Value);
        invitation.ExpiresAt = clock.GetUtcNow().UtcDateTime.AddDays(7);
        invitation.Token = "dispatch-pending:" + invitation.Id.ToString("N");
        await OnboardingValidation.ValidateAsync(db, invitation, actor, ct);
        var normalized = c.Email.ToUpperInvariant();

        if (await db.Users.AnyAsync(x => x.Email.ToUpper() == normalized, ct) ||
            await db.Invitations.AnyAsync(
                x => x.Email.ToUpper() == normalized && x.Status == InvitationStatus.Pending,
                ct))
            throw new ApiException(409, "An account or pending invitation already exists for this email.");

        var requirements = await store.RequirementsAsync(c, ct);
        var documents = await db.CandidateDocuments.Include(x => x.File).Where(x
                            => x.CandidateOnboardingId == c.Id &&
                               x.IsCurrent &&
                               x.Status == CandidateDocumentStatus.Verified).ToListAsync(ct);
        c.Handoff = new()
        {
            Details = OnboardingStore.Clone(c.Details), Salary = OnboardingStore.Clone(c.SalaryBreakdown),
            VerifiedFileIds = documents.Where(d => requirements.Any(r => OnboardingStore.Matches(d, r)))
                                       .Select(d => d.FileId).ToList(),
            Requirements = requirements.Select(r => new FrozenRequirement(
                r.Id,
                r.Name,
                r.IsMandatory,
                r.AllowedFileTypes,
                r.MaxFileSizeMb)).ToList()
        };
        db.Invitations.Add(invitation);
        c.InvitationId = invitation.Id;
        c.ConversionStatus = ConversionStatus.Pending;
        dispatch.Stage(c, OnboardingDispatchKind.ClerkInvitation);
    }
}