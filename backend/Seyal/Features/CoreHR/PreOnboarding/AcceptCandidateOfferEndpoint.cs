using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class AcceptCandidateOfferRequest : OnboardingMutationRequest { }

public sealed class AcceptCandidateOfferEndpoint(AppDbContext db, OnboardingStore store, TimeProvider clock)
    : Endpoint<AcceptCandidateOfferRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/accept-offer");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(AcceptCandidateOfferRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);
        CandidateLifecycleService.Accept(c, clock.GetUtcNow().UtcDateTime);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}