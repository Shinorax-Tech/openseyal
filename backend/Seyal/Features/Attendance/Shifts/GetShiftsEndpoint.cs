using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

public class GetShiftsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetShiftsEndpoint(AppDbContext dbContext,
                               ICurrentUserService currentUser) : Endpoint<GetShiftsRequest, Paging<ShiftResponse>>
{
    public override void Configure()
    {
        Get("shifts");
        Group<AttendanceGroup>();
        Definition.AnyPermission(
            AppPermissions.AttendanceManage,
            AppPermissions.AttendanceRead,
            AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(GetShiftsRequest req, CancellationToken ct)
    {
        var query = dbContext.Shifts.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.AttendanceManage, AppPermissions.AttendanceRead, AppPermissions.EmployeesManage],
            false,
            false,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(ShiftResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}