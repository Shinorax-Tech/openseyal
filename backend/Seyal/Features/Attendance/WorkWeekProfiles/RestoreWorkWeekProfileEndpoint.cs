using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

public class RestoreWorkWeekProfileRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreWorkWeekProfileEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser)
    : Endpoint<RestoreWorkWeekProfileRequest, WorkWeekProfileResponse, UpdateWorkWeekProfileMapper>
{
    public override void Configure()
    {
        Post("work-week-profiles/{id}/restore");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(RestoreWorkWeekProfileRequest req, CancellationToken ct)
    {
        var profile = await dbContext.WorkWeekProfiles.AuthorizeScope(
                                         currentUser,
                                         AppPermissions.AttendanceManage)
                                     .IgnoreQueryFilters(["SoftDelete"])
                                     .Include(w => w.Branch)
                                     .FirstOrDefaultAsync(w => w.Id == req.Id && w.DeletedAt != null, ct);

        if (profile == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(profile, req.IfMatch);

        profile.DeletedAt = null;

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw new ApiException(409, "Cannot restore due to a database constraint violation.");
        }

        await Send.OkAsync(Map.FromEntity(profile), ct);
    }
}