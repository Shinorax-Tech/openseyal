using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class GetPublicHolidayRequest
{
    public Guid Id { get; set; }
}

public class GetPublicHolidayEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser)
    : Endpoint<GetPublicHolidayRequest, PublicHolidayResponse>
{
    public override void Configure()
    {
        Get("public-holidays/{id}");
        Group<AttendanceGroup>();
        Definition.AnyPermission(AppPermissions.PublicHolidaysManage, AppPermissions.AttendanceRead);
    }

    public override async Task HandleAsync(GetPublicHolidayRequest req, CancellationToken ct)
    {
        var holiday = await dbContext.PublicHolidays.AuthorizeAnyScope(
                                         currentUser,
                                         [AppPermissions.PublicHolidaysManage, AppPermissions.AttendanceRead],
                                         false,
                                         false,
                                         true)
                                     .AsNoTracking()
                                     .Where(h => h.Id == req.Id)
                                     .Select(PublicHolidayResponse.Projection)
                                     .FirstOrDefaultAsync(ct);

        if (holiday == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(holiday, ct);
    }
}