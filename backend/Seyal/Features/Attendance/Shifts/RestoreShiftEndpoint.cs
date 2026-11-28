using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

public class RestoreShiftRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreShiftEndpoint(AppDbContext dbContext,
                                  ICurrentUserService currentUser)
    : Endpoint<RestoreShiftRequest, ShiftResponse, UpdateShiftMapper>
{
    public override void Configure()
    {
        Post("shifts/{id}/restore");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(RestoreShiftRequest req, CancellationToken ct)
    {
        var shift = await dbContext.Shifts.AuthorizeScope(
                                       currentUser,
                                       AppPermissions.AttendanceManage)
                                   .IgnoreQueryFilters(["SoftDelete"])
                                   .Include(s => s.Branch)
                                   .Include(s => s.Assignments)
                                   .FirstOrDefaultAsync(s => s.Id == req.Id && s.DeletedAt != null, ct);

        if (shift == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var duplicateExists = await dbContext.Shifts
                                             .AnyAsync(
                                                 s => s.OrganizationId == shift.OrganizationId &&
                                                      s.Id != shift.Id &&
                                                      EF.Functions.ILike(s.Name, shift.Name),
                                                 ct);

        if (duplicateExists)
            throw new ApiException(409, "Cannot restore because another active shift with this name already exists.");

        dbContext.RequireVersion(shift, req.IfMatch);

        shift.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await Send.OkAsync(Map.FromEntity(shift), ct);
    }
}