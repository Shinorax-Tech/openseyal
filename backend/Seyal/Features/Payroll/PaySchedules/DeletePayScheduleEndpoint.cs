using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PaySchedules;

public class DeletePayScheduleRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeletePayScheduleEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeletePayScheduleRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<PayScheduleGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(DeletePayScheduleRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var schedule = await dbContext.PaySchedules
                                      .FirstOrDefaultAsync(
                                          p => p.Id == req.Id && p.OrganizationId == organizationId,
                                          ct);

        if (schedule == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<PaySchedule>(schedule, req.IfMatch);

        dbContext.PaySchedules.Remove(schedule);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}