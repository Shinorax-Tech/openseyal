using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class ConvertCandidateRequest : OnboardingMutationRequest { }

public sealed class ConvertCandidateEndpoint(AppDbContext db,
                                             OnboardingStore store,
                                             CandidateLifecycleService lifecycle)
    : Endpoint<ConvertCandidateRequest, ConversionResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/convert");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(ConvertCandidateRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);
        await lifecycle.ConvertAsync(c, ct);
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        HttpContext.Response.Headers.ETag = ConcurrencyTokenHelper.ToHeader(c.xmin);
        await Send.ResponseAsync(new(c.Id, c.InvitationId!.Value, c.ConversionStatus, c.xmin.ToString()), 202, ct);
    }
}