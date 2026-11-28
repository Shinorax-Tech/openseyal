using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class GetEarnedLeaveBenefitScheduleVersionEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetEarnedLeaveVersionRequest, EarnedLeaveBenefitScheduleResponse>
{
    public override void Configure()
    {
        Get("earned-benefit-schedules/{id}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesRead);
    }

    public override async Task HandleAsync(GetEarnedLeaveVersionRequest req, CancellationToken ct)
    {
        var version = await db.EarnedLeaveBenefitSchedules.AsNoTracking()
                              .AuthorizeScope(user, AppPermissions.LeavesRead)
                              .SingleOrDefaultAsync(s => s.Id == req.Id, ct);

        if (version == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(EarnedLeaveBenefitScheduleResponse.From(version), ct);
    }
}