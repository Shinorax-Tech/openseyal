using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class DeletePublicHolidayRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeletePublicHolidayEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser) : Endpoint<DeletePublicHolidayRequest>
{
    public override void Configure()
    {
        Delete("public-holidays/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(DeletePublicHolidayRequest req, CancellationToken ct)
    {
        var holiday = await dbContext.PublicHolidays
                                     .AuthorizeScope(
                                         currentUser,
                                         AppPermissions.PublicHolidaysManage)
                                     .FirstOrDefaultAsync(h => h.Id == req.Id, ct);

        if (holiday == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(holiday, req.IfMatch);

        dbContext.PublicHolidays.Remove(holiday);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}