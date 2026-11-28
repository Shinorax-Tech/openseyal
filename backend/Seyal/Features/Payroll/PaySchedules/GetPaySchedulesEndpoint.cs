using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PaySchedules;

public class GetPaySchedulesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPaySchedulesEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetPaySchedulesRequest, Paging<PayScheduleResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<PayScheduleGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetPaySchedulesRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.PaySchedules
                             .AsNoTracking()
                             .Where(p => p.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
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
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}