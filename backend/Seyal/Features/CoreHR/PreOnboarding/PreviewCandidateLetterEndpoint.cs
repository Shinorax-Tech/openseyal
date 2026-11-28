using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class PreviewCandidateLetterRequest : OnboardingIdRequest
{
    public OnboardingTemplateType Type { get; set; }
    public Guid? TemplateId { get; set; }
}

public sealed class PreviewCandidateLetterEndpoint(OnboardingStore store,
                                                   OnboardingLetterService letters,
                                                   OfferSalaryService salary)
    : Endpoint<PreviewCandidateLetterRequest, LetterPreviewResponse>
{
    public override void Configure()
    {
        Post("onboarding/candidates/{id}/preview-letter");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(PreviewCandidateLetterRequest req, CancellationToken ct)
    {
        if (!Enum.IsDefined(req.Type))
            throw new ApiException(400, "Invalid letter type.");

        var c = await store.LoadAsync(req.Id, null, ct);
        if (c.Status == CandidateStatus.Draft)
            c.SalaryBreakdown = await salary.CalculateAsync(c, ct);
        var template = await letters.ResolveAsync(
                           c,
                           req.Type,
                           req.TemplateId ??
                           (req.Type == OnboardingTemplateType.OfferLetter ? c.OfferTemplateId : c.JoiningTemplateId),
                           ct);
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(
            await letters.RenderAsync(c, template, "https://candidate.example/portal?token=PREVIEW", ct),
            ct);
    }
}