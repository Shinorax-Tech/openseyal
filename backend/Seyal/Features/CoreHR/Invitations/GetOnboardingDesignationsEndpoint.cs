using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public sealed class GetOnboardingDesignationsRequest : OnboardingOptionsRequest;

public sealed class GetOnboardingDesignationsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOnboardingDesignationsRequest, Paging<OnboardingOption>>
{
    public override void Configure()
    {
        Get("onboarding/options/designations");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(GetOnboardingDesignationsRequest req, CancellationToken ct)
    {
        await OnboardingOptionsQuery.ValidateContextAsync(db, user, req.BranchId, req.DepartmentId, ct);
        var query = db.Designations.AsNoTracking()
                      .Where(d => req.DepartmentId.HasValue && d.DepartmentId == req.DepartmentId)
                      .Select(d => new OnboardingOption { Id = d.Id, Name = d.Title });
        await Send.OkAsync(await OnboardingOptionsQuery.PageAsync(query, req, ct), ct);
    }
}