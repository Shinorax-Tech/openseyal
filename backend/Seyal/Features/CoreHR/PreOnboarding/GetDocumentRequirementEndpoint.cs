using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetDocumentRequirementEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<OnboardingIdRequest, RequirementResponse>
{
    public override void Configure()
    {
        Get("onboarding/document-requirements/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingIdRequest req, CancellationToken ct)
    {
        var result =
            await db.BranchDocumentRequirements.AsNoTracking()
                    .AuthorizeScope(user, AppPermissions.EmployeesManage, includeOrganizationDefaults: true)
                    .Where(x => x.Id == req.Id).Select(RequirementResponse.Projection).SingleOrDefaultAsync(ct) ??
            throw new ApiException(404, "Resource not found.");
        await Send.OkAsync(result, ct);
    }
}