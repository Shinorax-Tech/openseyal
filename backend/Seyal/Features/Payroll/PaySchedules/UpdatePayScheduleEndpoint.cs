using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PaySchedules;

public class UpdatePayScheduleEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdatePayScheduleRequest, PayScheduleResponse, UpdatePayScheduleMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<PayScheduleGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpdatePayScheduleRequest req, CancellationToken ct)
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

        Map.UpdateEntity(req, schedule);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(schedule);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdatePayScheduleMapper : Mapper<UpdatePayScheduleRequest, PayScheduleResponse, PaySchedule>
{
    public override PaySchedule UpdateEntity(UpdatePayScheduleRequest r, PaySchedule schedule)
    {
        schedule.PayScheduleType = r.PayScheduleType;
        schedule.PayDay = r.PayDay;
        schedule.CustomPayDay = r.PayDay == PayDayType.CustomDay ? r.CustomPayDay : null;
        schedule.WorkingDaysCalculationType = r.WorkingDaysCalculationType;
        schedule.FixedWorkingDays =
            r.WorkingDaysCalculationType == WorkingDaysCalculationType.FixedWorkingDaysPerMonth
                ? r.FixedWorkingDays
                : null;
        schedule.IncludeHolidays = r.IncludeHolidays;
        schedule.IncludeWeekends = r.IncludeWeekends;
        schedule.MidMonthJoinBehavior = r.MidMonthJoinBehavior;
        schedule.DeferralCutoffDay = r.DeferralCutoffDay;

        return schedule;
    }

    public override PayScheduleResponse FromEntity(PaySchedule e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            PayScheduleType = e.PayScheduleType,
            PayDay = e.PayDay,
            CustomPayDay = e.CustomPayDay,
            WorkingDaysCalculationType = e.WorkingDaysCalculationType,
            FixedWorkingDays = e.FixedWorkingDays,
            IncludeHolidays = e.IncludeHolidays,
            IncludeWeekends = e.IncludeWeekends,
            MidMonthJoinBehavior = e.MidMonthJoinBehavior,
            DeferralCutoffDay = e.DeferralCutoffDay,
            ConcurrencyToken = e.xmin.ToString()
        };
}