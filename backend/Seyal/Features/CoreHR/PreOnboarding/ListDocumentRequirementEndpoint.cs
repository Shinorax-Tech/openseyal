using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class ListDocumentRequirementEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<OnboardingListRequest, Paging<RequirementResponse>>
{
    public override void Configure()
    {
        Get("onboarding/document-requirements");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingListRequest req, CancellationToken ct)
    {
        var query = db.BranchDocumentRequirements.AsNoTracking().AuthorizeScope(
            user,
            AppPermissions.EmployeesManage,
            includeOrganizationDefaults: true);
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);
        await Send.OkAsync(await query.Select(RequirementResponse.Projection).GridifyAsync(req, ct), ct);
    }
}