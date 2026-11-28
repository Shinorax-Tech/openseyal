using System.Text.Encodings.Web;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class RefreshCandidatePortalLinkRequest : OnboardingMutationRequest
{
    public int ValidityDays { get; set; } = 7;
    public bool SendEmail { get; set; } = true;
}

public sealed class RefreshCandidatePortalLinkEndpoint(AppDbContext db,
                                                       OnboardingStore store,
                                                       CandidatePortalAccess access,
                                                       OnboardingDispatchService dispatch)
    : Endpoint<RefreshCandidatePortalLinkRequest, PortalLinkResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/portal-link/refresh");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(RefreshCandidatePortalLinkRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await store.LoadAsync(req.Id, req.IfMatch, ct);

        if (c.Status is CandidateStatus.Draft or CandidateStatus.OfferRevoked or CandidateStatus.Onboarded ||
            c.ConversionStatus != ConversionStatus.None)
            throw new ApiException(409, "Portal access is unavailable for this candidate.");

        var url = access.Generate(c, req.ValidityDays);
        await dispatch.RefreshPendingLinksAsync(c, url, ct);

        if (req.SendEmail)
        {
            dispatch.Stage(
                c,
                OnboardingDispatchKind.PortalLink,
                new(
                    "Your candidate portal",
                    "<p>Access your onboarding portal: <a href=\"" +
                    HtmlEncoder.Default.Encode(url) +
                    "\">Open portal</a></p>"));
        }
        store.Touch(c);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(new(url, c.TokenExpiresAt!.Value, c.xmin.ToString()), ct);
    }
}