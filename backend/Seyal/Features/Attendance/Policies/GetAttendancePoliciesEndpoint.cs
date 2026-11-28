using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

public class GetAttendancePoliciesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetAttendancePoliciesEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser)
    : Endpoint<GetAttendancePoliciesRequest, Paging<AttendancePolicyResponse>>
{
    public override void Configure()
    {
        Get("attendance-policies");
        Group<AttendanceGroup>();
        Definition.AnyPermission(AppPermissions.AttendanceManage, AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetAttendancePoliciesRequest req, CancellationToken ct)
    {
        var query = dbContext.AttendancePolicies.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead],
            false,
            false,
            true).AsNoTracking();
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query.Select(AttendancePolicyResponse.Projection).GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}