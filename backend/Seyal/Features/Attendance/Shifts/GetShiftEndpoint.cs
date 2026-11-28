using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

public class GetShiftRequest
{
    public Guid Id { get; set; }
}

public class GetShiftEndpoint(AppDbContext dbContext,
                              ICurrentUserService currentUser) : Endpoint<GetShiftRequest, ShiftResponse>
{
    public override void Configure()
    {
        Get("shifts/{id}");
        Group<AttendanceGroup>();
        Definition.AnyPermission(
            AppPermissions.AttendanceManage,
            AppPermissions.AttendanceRead,
            AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(GetShiftRequest req, CancellationToken ct)
    {
        var shift = await dbContext.Shifts.AuthorizeAnyScope(
                                       currentUser,
                                       [
                                           AppPermissions.AttendanceManage, AppPermissions.AttendanceRead,
                                           AppPermissions.EmployeesManage
                                       ],
                                       false,
                                       false,
                                       true)
                                   .AsNoTracking()
                                   .Where(s => s.Id == req.Id)
                                   .Select(ShiftResponse.Projection)
                                   .FirstOrDefaultAsync(ct);

        if (shift == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(shift, ct);
    }
}