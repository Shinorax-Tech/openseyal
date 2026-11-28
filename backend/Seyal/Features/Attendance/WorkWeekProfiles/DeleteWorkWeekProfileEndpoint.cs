using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

public class DeleteWorkWeekProfileRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteWorkWeekProfileEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser) : Endpoint<DeleteWorkWeekProfileRequest>
{
    public override void Configure()
    {
        Delete("work-week-profiles/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(DeleteWorkWeekProfileRequest req, CancellationToken ct)
    {
        var profile = await dbContext.WorkWeekProfiles
                                     .AuthorizeScope(
                                         currentUser,
                                         AppPermissions.AttendanceManage).FirstOrDefaultAsync(w => w.Id == req.Id, ct);

        if (profile == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(profile, req.IfMatch);

        var assignedBranchesCount = await dbContext.Branches.CountAsync(b => b.WorkWeekProfileId == req.Id, ct);

        if (assignedBranchesCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this profile because {assignedBranchesCount} branch(es) are currently assigned to it.");
        }

        var assignedEmployeesCount = await dbContext.Employees.CountAsync(e => e.WorkWeekProfileId == req.Id, ct);

        if (assignedEmployeesCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this profile because {assignedEmployeesCount} employee(s) have overridden schedules assigned to it.");
        }

        dbContext.WorkWeekProfiles.Remove(profile);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}