using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class ListCandidateEndpoint(AppDbContext db, ICurrentUserService user, OnboardingStore store)
    : Endpoint<OnboardingListRequest, Paging<CandidateSummaryResponse>>
{
    public override void Configure()
    {
        Get("onboarding/candidates");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingListRequest req, CancellationToken ct)
    {
        HttpContext.Response.Headers.CacheControl = "no-store";
        var query = db.CandidateOnboardings.AsNoTracking().AuthorizeScope(user, AppPermissions.EmployeesManage);
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);
        await Send.OkAsync(await store.Summaries(query).GridifyAsync(req, ct), ct);
    }
}