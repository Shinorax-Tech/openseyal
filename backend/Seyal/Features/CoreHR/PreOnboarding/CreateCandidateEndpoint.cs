using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class CreateCandidateEndpoint(AppDbContext db,
                                            ICurrentUserService user,
                                            OnboardingStore store,
                                            OfferSalaryService salary)
    : Endpoint<CandidateInput, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(CandidateInput req, CancellationToken ct)
    {
        HttpContext.Response.Headers.CacheControl = "no-store";
        await using var tx = await store.BeginAsync(ct);

        if (user.EmployeeId == null)
            throw new ApiException(403, "An HR employee profile is required.");

        var c = new CandidateOnboarding
        {
            OrganizationId = user.OrganizationId!.Value, CreatedById = user.EmployeeId.Value,
            CreatedByUserId = user.UserId!.Value
        };
        await store.PopulateAsync(c, req, ct);
        c.SalaryBreakdown = await salary.CalculateAsync(c, ct);
        db.CandidateOnboardings.Add(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var result = await store.DetailAsync(c, ct);
        await Send.CreatedAtAsync<GetCandidateEndpoint>(new { id = c.Id }, result, cancellation: ct);
    }
}