using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Policies;

public class DeleteAttendancePolicyRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteAttendancePolicyEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser) : Endpoint<DeleteAttendancePolicyRequest>
{
    public override void Configure()
    {
        Delete("attendance-policies/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(DeleteAttendancePolicyRequest req, CancellationToken ct)
    {
        var policy = await dbContext.AttendancePolicies
                                    .AuthorizeScope(
                                        currentUser,
                                        AppPermissions.AttendanceManage).FirstOrDefaultAsync(p => p.Id == req.Id, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(policy, req.IfMatch);

        dbContext.AttendancePolicies.Remove(policy);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}