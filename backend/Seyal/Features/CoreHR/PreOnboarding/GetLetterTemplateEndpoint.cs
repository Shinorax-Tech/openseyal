using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetLetterTemplateEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<OnboardingIdRequest, LetterTemplateResponse>
{
    public override void Configure()
    {
        Get("onboarding/templates/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.AnyPermission(AppPermissions.NotificationTemplatesManage, AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingIdRequest req, CancellationToken ct)
    {
        var result = await db.OnboardingTemplates.AsNoTracking()
                             .AuthorizeAnyScope(
                                 user,
                                 [AppPermissions.NotificationTemplatesManage, AppPermissions.EmployeesManage],
                                 includeOrganizationDefaults: true).Where(x => x.Id == req.Id)
                             .Select(LetterTemplateResponse.Projection).SingleOrDefaultAsync(ct) ??
                     throw new ApiException(404, "Resource not found.");
        await Send.OkAsync(result, ct);
    }
}