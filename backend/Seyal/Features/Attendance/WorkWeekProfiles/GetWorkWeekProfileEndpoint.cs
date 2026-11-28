using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

public class GetWorkWeekProfileRequest
{
    public Guid Id { get; set; }
}

public class GetWorkWeekProfileEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser)
    : Endpoint<GetWorkWeekProfileRequest, WorkWeekProfileResponse>
{
    public override void Configure()
    {
        Get("work-week-profiles/{id}");
        Group<AttendanceGroup>();
        Definition.AnyPermission(AppPermissions.AttendanceManage, AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetWorkWeekProfileRequest req, CancellationToken ct)
    {
        var profile = await dbContext.WorkWeekProfiles.AuthorizeAnyScope(
                                         currentUser,
                                         [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead],
                                         false,
                                         false,
                                         true)
                                     .AsNoTracking()
                                     .Where(w => w.Id == req.Id)
                                     .Select(WorkWeekProfileResponse.Projection)
                                     .FirstOrDefaultAsync(ct);

        if (profile == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(profile, ct);
    }
}