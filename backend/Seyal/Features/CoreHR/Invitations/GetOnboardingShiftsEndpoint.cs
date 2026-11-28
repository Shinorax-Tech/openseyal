using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public sealed class GetOnboardingShiftsRequest : OnboardingScheduleOptionsRequest;

public sealed class GetOnboardingShiftsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOnboardingShiftsRequest, Paging<OnboardingOption>>
{
    public override void Configure()
    {
        Get("onboarding/options/shifts");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(GetOnboardingShiftsRequest req, CancellationToken ct)
    {
        await OnboardingOptionsQuery.ValidateScheduleContextAsync(db, user, req, ct);
        var query = db.Shifts.AsNoTracking();
        query = req.BranchId.HasValue
                    ? query.Where(s => s.BranchId == null || s.BranchId == req.BranchId)
                    : query.AuthorizeAnyScope(
                        user,
                        [AppPermissions.EmployeesManage, AppPermissions.OrganizationManage],
                        includeOrganizationDefaults: true);
        await Send.OkAsync(
            await OnboardingOptionsQuery.PageSchedulesAsync(
                query.Select(s => new OnboardingScheduleOption { Id = s.Id, Name = s.Name, BranchId = s.BranchId }),
                req,
                ct),
            ct);
    }
}