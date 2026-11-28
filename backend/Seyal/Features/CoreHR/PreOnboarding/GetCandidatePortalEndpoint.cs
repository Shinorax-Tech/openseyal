using Seyal.Data;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetCandidatePortalEndpoint(AppDbContext db,
                                               CandidatePortalService portal,
                                               OnboardingStore store,
                                               TimeProvider clock) : EndpointWithoutRequest<CandidateDetailResponse>
{
    public override void Configure()
    {
        Get("onboarding/portal");
        Group<CoreHRGroup>();
        AllowAnonymous();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var c = await portal.LoadAsync(HttpContext, null, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var activityId = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO \"CandidatePortalActivities\" (\"Id\", \"OrganizationId\", \"CandidateOnboardingId\", \"LastAccessedAt\", \"CreatedAt\", \"UpdatedAt\") VALUES ({activityId}, {c.OrganizationId}, {c.Id}, {now}, {now}, {now}) ON CONFLICT (\"OrganizationId\", \"CandidateOnboardingId\") DO UPDATE SET \"LastAccessedAt\" = EXCLUDED.\"LastAccessedAt\", \"UpdatedAt\" = EXCLUDED.\"UpdatedAt\"",
            ct);
        await Send.OkAsync(await store.DetailAsync(c, ct, true), ct);
    }
}