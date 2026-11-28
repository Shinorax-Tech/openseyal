using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PaySchedules;

public class CreatePayScheduleEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser)
    : Endpoint<CreatePayScheduleRequest, PayScheduleResponse, CreatePayScheduleMapper>
{
    public override void Configure()
    {
        Post("");
        Group<PayScheduleGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(CreatePayScheduleRequest req, CancellationToken ct)
    {
        var schedule = Map.ToEntity(req, currentUser.OrganizationId!.Value);

        dbContext.PaySchedules.Add(schedule);
        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(schedule);

        await Send.CreatedAtAsync<GetPayScheduleEndpoint>(new { id = schedule.Id }, response, cancellation: ct);
    }
}

public sealed class CreatePayScheduleMapper : Mapper<CreatePayScheduleRequest, PayScheduleResponse, PaySchedule>
{
    public PaySchedule ToEntity(CreatePayScheduleRequest r, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            PayScheduleType = r.PayScheduleType,
            PayDay = r.PayDay,
            CustomPayDay = r.PayDay == PayDayType.CustomDay ? r.CustomPayDay : null,
            WorkingDaysCalculationType = r.WorkingDaysCalculationType,
            FixedWorkingDays = r.WorkingDaysCalculationType == WorkingDaysCalculationType.FixedWorkingDaysPerMonth
                                   ? r.FixedWorkingDays
                                   : null,
            IncludeHolidays = r.IncludeHolidays,
            IncludeWeekends = r.IncludeWeekends,
            MidMonthJoinBehavior = r.MidMonthJoinBehavior,
            DeferralCutoffDay = r.DeferralCutoffDay
        };

    public override PayScheduleResponse FromEntity(PaySchedule s)
        => new()
        {
            DeletedAt = s.DeletedAt,
            Id = s.Id,
            PayScheduleType = s.PayScheduleType,
            PayDay = s.PayDay,
            CustomPayDay = s.CustomPayDay,
            WorkingDaysCalculationType = s.WorkingDaysCalculationType,
            FixedWorkingDays = s.FixedWorkingDays,
            IncludeHolidays = s.IncludeHolidays,
            IncludeWeekends = s.IncludeWeekends,
            MidMonthJoinBehavior = s.MidMonthJoinBehavior,
            DeferralCutoffDay = s.DeferralCutoffDay,
            ConcurrencyToken = s.xmin.ToString()
        };
}