using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

public class GetAttendancePolicyRequest
{
    public Guid Id { get; set; }

    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetAttendancePolicyEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser)
    : Endpoint<GetAttendancePolicyRequest, AttendancePolicyResponse>
{
    public override void Configure()
    {
        Get("attendance-policies/{id}");
        Group<AttendanceGroup>();
        Definition.AnyPermission(AppPermissions.AttendanceManage, AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetAttendancePolicyRequest req, CancellationToken ct)
    {
        var query = dbContext.AttendancePolicies.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead],
            false,
            false,
            true).AsNoTracking();
        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var policy = await query.Where(p => p.Id == req.Id)
                                .Select(AttendancePolicyResponse.Projection).FirstOrDefaultAsync(ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await Send.OkAsync(policy, ct);
    }
}