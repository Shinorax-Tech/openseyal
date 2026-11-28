using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class SendCandidateJoiningLetterRequest : OnboardingMutationRequest
{
    public int ValidityDays { get; set; } = 7;
    public Guid? TemplateId { get; set; }
}

public sealed class SendCandidateJoiningLetterEndpoint(AppDbContext db,
                                                       OnboardingStore store,
                                                       CandidateLifecycleService lifecycle)
    : Endpoint<SendCandidateJoiningLetterRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/send-joining-letter");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(SendCandidateJoiningLetterRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);
        await lifecycle.SendJoiningAsync(c, req.TemplateId, req.ValidityDays, ct);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}