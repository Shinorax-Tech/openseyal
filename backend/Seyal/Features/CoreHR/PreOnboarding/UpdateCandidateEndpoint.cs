using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class UpdateCandidateEndpoint(AppDbContext db, OnboardingStore store, OfferSalaryService salary)
    : Endpoint<UpdateCandidateRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Patch("onboarding/candidates/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpdateCandidateRequest req, CancellationToken ct)
    {
        HttpContext.Response.Headers.CacheControl = "no-store";
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);

        if (c.Status != CandidateStatus.Draft)
            throw new ApiException(409, "Only drafts may be edited; revoke and replace sent offers.");

        await store.PopulateAsync(c, req, ct);
        c.SalaryBreakdown = await salary.CalculateAsync(c, ct);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.OkAsync(await store.DetailAsync(c, ct), ct);
    }
}