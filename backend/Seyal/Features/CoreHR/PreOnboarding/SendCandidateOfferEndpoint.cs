using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class SendCandidateOfferRequest : OnboardingMutationRequest
{
    public int ValidityDays { get; set; } = 7;
    public Guid? TemplateId { get; set; }
}

public sealed class SendCandidateOfferEndpoint(AppDbContext db,
                                               OnboardingStore store,
                                               CandidateLifecycleService lifecycle)
    : Endpoint<SendCandidateOfferRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/send-offer");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(SendCandidateOfferRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);
        await lifecycle.SendOfferAsync(c, req.ValidityDays, req.TemplateId, ct);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}