using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class RestorePublicHolidayRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestorePublicHolidayEndpoint(AppDbContext dbContext,
                                          ICurrentUserService currentUser)
    : Endpoint<RestorePublicHolidayRequest, PublicHolidayResponse, UpdatePublicHolidayMapper>
{
    public override void Configure()
    {
        Post("public-holidays/{id}/restore");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(RestorePublicHolidayRequest req, CancellationToken ct)
    {
        var holiday = await dbContext.PublicHolidays.AuthorizeScope(
                                         currentUser,
                                         AppPermissions.PublicHolidaysManage)
                                     .IgnoreQueryFilters(["SoftDelete"])
                                     .FirstOrDefaultAsync(h => h.Id == req.Id && h.DeletedAt != null, ct);

        if (holiday == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var duplicateExists = await dbContext.PublicHolidays
                                             .AnyAsync(
                                                 h => h.OrganizationId == holiday.OrganizationId &&
                                                      h.Id != holiday.Id &&
                                                      h.Date == holiday.Date &&
                                                      h.BranchId == holiday.BranchId &&
                                                      EF.Functions.ILike(h.Name, holiday.Name),
                                                 ct);

        if (duplicateExists)
        {
            throw new ApiException(
                409,
                "Cannot restore because another active holiday with this name and date already exists for this scope.");
        }

        dbContext.RequireVersion(holiday, req.IfMatch);

        holiday.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(holiday), ct);
    }
}