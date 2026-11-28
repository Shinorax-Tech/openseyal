using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetCandidateEndpoint(OnboardingStore store) : Endpoint<OnboardingIdRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Get("onboarding/candidates/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingIdRequest req, CancellationToken ct)
    {
        HttpContext.Response.Headers.CacheControl = "no-store";
        var c = await store.LoadAsync(req.Id, null, ct);
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}