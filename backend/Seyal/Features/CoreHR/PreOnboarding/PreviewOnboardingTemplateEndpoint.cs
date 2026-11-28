using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class PreviewOnboardingTemplateEndpoint(OnboardingStore store)
    : Endpoint<LetterTemplateInput, LetterPreviewResponse>
{
    public override void Configure()
    {
        Post("onboarding/templates/preview");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(LetterTemplateInput req, CancellationToken ct)
    {
        await store.ValidateBranchAsync(req.BranchId, AppPermissions.NotificationTemplatesManage, ct);
        var payload = new Dictionary<string, object>
        {
            ["Candidate"] = new Dictionary<string, object>
                { ["Name"] = "Jane Doe", ["FirstName"] = "Jane", ["Email"] = "jane@example.com" },
            ["Organization"] = new Dictionary<string, object>
                { ["Name"] = "Example Organization", ["Address"] = "Example address" },
            ["Offer"] = new Dictionary<string, object>
            {
                ["AnnualCtc"] = 1200000m, ["MonthlyGross"] = 100000m, ["JoiningDate"] = "2026-12-01",
                ["RoleTitle"] = "Engineer", ["Department"] = "Engineering", ["Branch"] = "Head Office"
            },
            ["MagicPortalUrl"] = "https://candidate.example/portal?token=PREVIEW"
        };
        await Send.OkAsync(
            await OnboardingLetterService.RenderSourceAsync(
                req.SubjectTemplate,
                req.BodyTemplate,
                payload,
                new()
                {
                    AnnualCtc = 1200000m, MonthlyGross = 100000m,
                    Lines = [new(null, "Basic", "Earning", ComponentValueType.FlatAmount, 100000, 100000, 1200000)]
                },
                ct),
            ct);
    }
}