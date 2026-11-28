using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Shifts;

public class DeleteShiftRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteShiftEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser) : Endpoint<DeleteShiftRequest>
{
    public override void Configure()
    {
        Delete("shifts/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(DeleteShiftRequest req, CancellationToken ct)
    {
        var shift = await dbContext.Shifts
                                   .AuthorizeScope(
                                       currentUser,
                                       AppPermissions.AttendanceManage).FirstOrDefaultAsync(s => s.Id == req.Id, ct);

        if (shift == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(shift, req.IfMatch);

        var assignedEmployeesCount = await dbContext.Employees.CountAsync(e => e.ShiftId == req.Id, ct);

        if (assignedEmployeesCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this shift because {assignedEmployeesCount} employee(s) are currently assigned to it. Reassign them first.");
        }

        dbContext.Shifts.Remove(shift);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}