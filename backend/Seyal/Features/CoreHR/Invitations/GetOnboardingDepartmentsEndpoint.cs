using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public sealed class GetOnboardingDepartmentsRequest : OnboardingOptionsRequest;

public sealed class GetOnboardingDepartmentsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOnboardingDepartmentsRequest, Paging<OnboardingOption>>
{
    public override void Configure()
    {
        Get("onboarding/options/departments");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(GetOnboardingDepartmentsRequest req, CancellationToken ct)
    {
        await OnboardingOptionsQuery.ValidateContextAsync(db, user, req.BranchId, req.DepartmentId, ct);
        var query = db.Departments.AsNoTracking().AuthorizeAnyScope(
                          user,
                          [AppPermissions.EmployeesManage, AppPermissions.OrganizationManage])
                      .Where(d => d.BranchId == req.BranchId)
                      .Select(d => new OnboardingOption { Id = d.Id, Name = d.Name });
        await Send.OkAsync(await OnboardingOptionsQuery.PageAsync(query, req, ct), ct);
    }
}