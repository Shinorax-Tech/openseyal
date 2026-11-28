using Seyal.Data;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class SubmitCandidatePortalRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

public sealed class SubmitCandidatePortalEndpoint(AppDbContext db, CandidatePortalService portal, OnboardingStore store)
    : Endpoint<SubmitCandidatePortalRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/portal/submit");
        Group<CoreHRGroup>();
        AllowAnonymous();
    }

    public override async Task HandleAsync(SubmitCandidatePortalRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await portal.LoadAsync(HttpContext, req.IfMatch, ct);
        await portal.SubmitAsync(c, ct);
        portal.Audit(c, "Candidate portal: SubmitCandidatePortal");
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.OkAsync(await store.DetailAsync(c, ct, true), ct);
    }
}