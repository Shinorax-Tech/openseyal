using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public sealed class GetOnboardingRolesRequest : OnboardingOptionsRequest;

public sealed class GetOnboardingRolesEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOnboardingRolesRequest, Paging<OnboardingRoleOption>>
{
    public override void Configure()
    {
        Get("onboarding/options/roles");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(GetOnboardingRolesRequest req, CancellationToken ct)
    {
        await OnboardingOptionsQuery.ValidateContextAsync(db, user, req.BranchId, req.DepartmentId, ct);

        // Only Id/Name are queryable. Permission data is used to enrich the selected page's grant capabilities.
        var query = db.Roles.AsNoTracking()
                      .Where(OnboardingValidation.DelegatableRoles(user, req.BranchId, req.DepartmentId, false))
                      .Select(r => new Role
                      {
                          Id = r.Id, Name = r.Name, IsScopedAssignable = r.IsScopedAssignable,
                          Permissions = r.Permissions.ToList()
                      });
        var page = await OnboardingOptionsQuery.PageAsync(
                       query,
                       req,
                       new GridifyMapper<Role>().AddMap("id", r => r.Id).AddMap("name", r => r.Name),
                       ct);
        var roles = page.Data.Select(r => new OnboardingRoleOption(
            r.Id,
            r.Name,
            OnboardingValidation.CanDelegate(user, r, null, null, false),
            r.Name != AppRoles.Admin && OnboardingValidation.CanDelegate(user, r, req.BranchId, null, false),
            req.DepartmentId.HasValue &&
            r.Name != AppRoles.Admin &&
            OnboardingValidation.CanDelegate(user, r, req.BranchId, req.DepartmentId, false),
            r.Name != AppRoles.Admin && OnboardingValidation.CanDelegate(user, r, null, null, true))).ToList();
        await Send.OkAsync(new() { Count = page.Count, Data = roles }, ct);
    }
}