using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public sealed class GetOnboardingWorkWeekProfilesRequest : OnboardingScheduleOptionsRequest;

public sealed class GetOnboardingWorkWeekProfilesEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOnboardingWorkWeekProfilesRequest, Paging<OnboardingOption>>
{
    public override void Configure()
    {
        Get("onboarding/options/work-week-profiles");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(GetOnboardingWorkWeekProfilesRequest req, CancellationToken ct)
    {
        await OnboardingOptionsQuery.ValidateScheduleContextAsync(db, user, req, ct);
        var query = db.WorkWeekProfiles.AsNoTracking();
        query = req.BranchId.HasValue
                    ? query.Where(w => w.BranchId == null || w.BranchId == req.BranchId)
                    : query.AuthorizeAnyScope(
                        user,
                        [AppPermissions.EmployeesManage, AppPermissions.OrganizationManage],
                        includeOrganizationDefaults: true);
        await Send.OkAsync(
            await OnboardingOptionsQuery.PageSchedulesAsync(
                query.Select(w => new OnboardingScheduleOption { Id = w.Id, Name = w.Name, BranchId = w.BranchId }),
                req,
                ct),
            ct);
    }
}