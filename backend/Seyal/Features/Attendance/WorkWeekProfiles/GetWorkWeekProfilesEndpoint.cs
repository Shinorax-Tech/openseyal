using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

public class GetWorkWeekProfilesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetWorkWeekProfilesEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser)
    : Endpoint<GetWorkWeekProfilesRequest, Paging<WorkWeekProfileResponse>>
{
    public override void Configure()
    {
        Get("work-week-profiles");
        Group<AttendanceGroup>();
        Definition.AnyPermission(AppPermissions.AttendanceManage, AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetWorkWeekProfilesRequest req, CancellationToken ct)
    {
        var query = dbContext.WorkWeekProfiles.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead],
            false,
            false,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(WorkWeekProfileResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}