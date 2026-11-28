using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class UpdateCandidateDetailsRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";

    public CandidateDetails Details { get; set; } = new();
}

public sealed class UpdateCandidateDetailsEndpoint(AppDbContext db,
                                                   CandidatePortalService portal,
                                                   OnboardingStore store,
                                                   TimeProvider clock)
    : Endpoint<UpdateCandidateDetailsRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/portal/details");
        Group<CoreHRGroup>();
        AllowAnonymous();
    }

    public override async Task HandleAsync(UpdateCandidateDetailsRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await portal.LoadAsync(HttpContext, req.IfMatch, ct);
        OnboardingStore.RequireEditable(c);

        if (req.Details == null)
            throw new ApiException(400, "Details are required.");

        OnboardingStore.ValidateDetails(req.Details, DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), false);
        c.Details = req.Details;
        portal.Audit(c, "Candidate portal: UpdateCandidateDetails");
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.OkAsync(await store.DetailAsync(c, ct, true), ct);
    }
}