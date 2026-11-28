using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class ListLetterTemplateEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<OnboardingListRequest, Paging<LetterTemplateResponse>>
{
    public override void Configure()
    {
        Get("onboarding/templates");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.AnyPermission(AppPermissions.NotificationTemplatesManage, AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingListRequest req, CancellationToken ct)
    {
        var query = db.OnboardingTemplates.AsNoTracking().AuthorizeAnyScope(
            user,
            [AppPermissions.NotificationTemplatesManage, AppPermissions.EmployeesManage],
            includeOrganizationDefaults: true);
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);
        await Send.OkAsync(await query.Select(LetterTemplateResponse.Projection).GridifyAsync(req, ct), ct);
    }
}