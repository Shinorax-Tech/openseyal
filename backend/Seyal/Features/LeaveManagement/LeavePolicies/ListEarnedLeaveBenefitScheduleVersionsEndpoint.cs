using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class ListEarnedLeaveBenefitScheduleVersionsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<EarnedLeaveDirectoryRequest, Paging<EarnedLeaveBenefitScheduleResponse>>
{
    public override void Configure()
    {
        Get("earned-benefit-schedules/versions");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesRead);
        Summary(s => s.Summary =
                         "List published organization benefit schedule versions, including future and inheritance versions.");
    }

    public override async Task HandleAsync(EarnedLeaveDirectoryRequest req, CancellationToken ct)
    {
        var query = db.EarnedLeaveBenefitSchedules.AsNoTracking().AuthorizeScope(user, AppPermissions.LeavesRead)
                      .OrderByDescending(s => s.EffectiveFrom).ThenBy(s => s.Id)
                      .Select(EarnedLeaveBenefitScheduleResponse.Projection);
        await Send.OkAsync(await query.GridifyAsync(req, ct), ct);
    }
}