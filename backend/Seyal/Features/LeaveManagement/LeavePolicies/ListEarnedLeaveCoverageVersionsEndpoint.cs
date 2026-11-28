using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class ListEarnedLeaveCoverageVersionsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<EarnedLeaveDirectoryRequest, Paging<EarnedLeaveCoverageResponse>>
{
    public override void Configure()
    {
        Get("earned-coverage/versions");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesRead);
        Summary(s => s.Summary = "List published earned leave coverage versions, including future versions.");
    }

    public override async Task HandleAsync(EarnedLeaveDirectoryRequest req, CancellationToken ct)
    {
        var query = EarnedLeaveCoverageReads.VisibleVersions(db, user)
                                            .OrderByDescending(c => c.EffectiveFrom).ThenBy(c => c.Id)
                                            .Select(EarnedLeaveCoverageResponse.Projection);
        await Send.OkAsync(await query.GridifyAsync(req, ct), ct);
    }
}