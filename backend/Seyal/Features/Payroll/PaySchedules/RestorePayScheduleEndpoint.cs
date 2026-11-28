using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PaySchedules;

public class RestorePayScheduleRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestorePayScheduleEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RestorePayScheduleRequest, PayScheduleResponse, UpdatePayScheduleMapper>
{
    public override void Configure()
    {
        Post("{id}/restore");
        Group<PayScheduleGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(RestorePayScheduleRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var schedule = await dbContext.PaySchedules
                                      .IgnoreQueryFilters(["SoftDelete"])
                                      .FirstOrDefaultAsync(
                                          c => c.Id == req.Id &&
                                               c.OrganizationId == organizationId &&
                                               c.DeletedAt != null,
                                          ct);

        if (schedule == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(schedule, req.IfMatch);

        schedule.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(schedule), ct);
    }
}