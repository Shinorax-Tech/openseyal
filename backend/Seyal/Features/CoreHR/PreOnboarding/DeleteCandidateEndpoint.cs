using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class DeleteCandidateEndpoint(AppDbContext db, OnboardingStore store)
    : Endpoint<OnboardingMutationRequest, EmptyResponse>
{
    public override void Configure()
    {
        Delete("onboarding/candidates/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingMutationRequest req, CancellationToken ct)
    {
        HttpContext.Response.Headers.CacheControl = "no-store";
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);

        if (c.Status is not (CandidateStatus.Draft or CandidateStatus.OfferRevoked) ||
            c.ConversionStatus != ConversionStatus.None)
            throw new ApiException(409, "Only draft or revoked candidates may be archived.");

        c.MagicTokenHash = null;
        db.CandidateOnboardings.Remove(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }
}