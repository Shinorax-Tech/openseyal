using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class ExtendCandidatePortalLinkRequest : OnboardingMutationRequest
{
    public int ValidityDays { get; set; } = 7;
}

public sealed class ExtendCandidatePortalLinkEndpoint(AppDbContext db, OnboardingStore store, TimeProvider clock)
    : Endpoint<ExtendCandidatePortalLinkRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/portal-link/extend");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(ExtendCandidatePortalLinkRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);
        CandidatePortalAccess.ValidateDays(req.ValidityDays);

        if (c.MagicTokenHash == null ||
            c.Status is CandidateStatus.Draft or CandidateStatus.OfferRevoked or CandidateStatus.Onboarded ||
            c.ConversionStatus != ConversionStatus.None)
            throw new ApiException(409, "No extendable candidate link.");

        c.TokenExpiresAt = clock.GetUtcNow().UtcDateTime.AddDays(req.ValidityDays);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}