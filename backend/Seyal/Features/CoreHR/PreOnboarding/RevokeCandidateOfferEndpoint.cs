using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class RevokeCandidateOfferRequest : OnboardingMutationRequest
{
    public string Reason { get; set; } = "";
}

public sealed class RevokeCandidateOfferEndpoint(AppDbContext db, OnboardingStore store, TimeProvider clock)
    : Endpoint<RevokeCandidateOfferRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/revoke-offer");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(RevokeCandidateOfferRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);
        CandidateLifecycleService.Revoke(c, req.Reason, clock.GetUtcNow().UtcDateTime);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}