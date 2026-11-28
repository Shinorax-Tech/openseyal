using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetOnboardingTemplateCatalogEndpoint : EndpointWithoutRequest<string[]>
{
    public override void Configure()
    {
        Get("onboarding/templates/catalog");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(OnboardingLetterService.Placeholders, ct);
}