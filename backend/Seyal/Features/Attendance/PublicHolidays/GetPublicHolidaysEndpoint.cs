using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class GetPublicHolidaysRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPublicHolidaysEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser)
    : Endpoint<GetPublicHolidaysRequest, Paging<PublicHolidayResponse>>
{
    public override void Configure()
    {
        Get("public-holidays");
        Group<AttendanceGroup>();
        Definition.AnyPermission(AppPermissions.PublicHolidaysManage, AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetPublicHolidaysRequest req, CancellationToken ct)
    {
        var query = dbContext.PublicHolidays.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.PublicHolidaysManage, AppPermissions.AttendanceRead],
            false,
            false,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(PublicHolidayResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}