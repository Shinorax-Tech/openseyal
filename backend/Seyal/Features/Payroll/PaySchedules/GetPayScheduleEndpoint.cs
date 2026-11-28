using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PaySchedules;

public class GetPayScheduleRequest
{
    public Guid Id { get; set; }
}

public class GetPayScheduleEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetPayScheduleRequest, PayScheduleResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<PayScheduleGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetPayScheduleRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var schedule = await dbContext.PaySchedules
                                      .AsNoTracking()
                                      .Where(p => p.Id == req.Id && p.OrganizationId == organizationId)
                                      .Select(p => new PayScheduleResponse
                                      {
                                          DeletedAt = p.DeletedAt,
                                          Id = p.Id,
                                          PayScheduleType = p.PayScheduleType,
                                          PayDay = p.PayDay,
                                          CustomPayDay = p.CustomPayDay,
                                          WorkingDaysCalculationType = p.WorkingDaysCalculationType,
                                          FixedWorkingDays = p.FixedWorkingDays,
                                          IncludeHolidays = p.IncludeHolidays,
                                          IncludeWeekends = p.IncludeWeekends,
                                          MidMonthJoinBehavior = p.MidMonthJoinBehavior,
                                          DeferralCutoffDay = p.DeferralCutoffDay,
                                          ConcurrencyToken = p.xmin.ToString()
                                      })
                                      .FirstOrDefaultAsync(ct);

        if (schedule == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(schedule, ct);
    }
}