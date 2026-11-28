using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class GetEarnedLeaveCoverageVersionEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetEarnedLeaveVersionRequest, EarnedLeaveCoverageResponse>
{
    public override void Configure()
    {
        Get("earned-coverage/{id:guid}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesRead);
    }

    public override async Task HandleAsync(GetEarnedLeaveVersionRequest req, CancellationToken ct)
    {
        var version = await EarnedLeaveCoverageReads.VisibleVersions(db, user)
                                                    .Select(EarnedLeaveCoverageResponse.Projection)
                                                    .SingleOrDefaultAsync(c => c.Id == req.Id, ct);

        if (version == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(version, ct);
    }
}