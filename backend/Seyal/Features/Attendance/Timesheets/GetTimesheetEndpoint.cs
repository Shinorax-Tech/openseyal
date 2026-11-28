using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

public class GetTimesheetRequest
{
    public Guid Id { get; set; }
}

public class GetTimesheetEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetTimesheetRequest, TimeSheetResponse>
{
    public override void Configure()
    {
        Get("attendance/timesheets/{id}");
        Group<AttendanceGroup>();
    }

    public override async Task HandleAsync(GetTimesheetRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var timeSheet = await dbContext.TimeSheets.AuthorizeScope(
                                           currentUser,
                                           AppPermissions.AttendanceRead,
                                           true,
                                           true)
                                       .AsNoTracking()
                                       .Include(t => t.Employee).ThenInclude(e => e.User)
                                       .Include(t => t.Employee.Branch)
                                       .Include(t => t.Employee.Department)
                                       .FirstOrDefaultAsync(t => t.Id == req.Id, ct);

        if (timeSheet == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new TimeSheetResponse
        {
            DeletedAt = timeSheet.DeletedAt,
            Id = timeSheet.Id,
            EmployeeId = timeSheet.EmployeeId,
            EmployeeCode = timeSheet.Employee.EmployeeCode,
            EmployeeName = timeSheet.Employee.User.FirstName + " " + timeSheet.Employee.User.LastName,
            BranchId = timeSheet.BranchId,
            BranchName = timeSheet.BranchName,
            DepartmentId = timeSheet.DepartmentId,
            DepartmentName = timeSheet.DepartmentName,
            Date = timeSheet.Date,
            HoursWorked = timeSheet.HoursWorked,
            HoursObserved = timeSheet.HoursObserved,
            Status = timeSheet.Status,
            ConcurrencyToken = timeSheet.xmin.ToString()
        };

        await TimesheetAccess.PopulateCapabilitiesAsync(dbContext, currentUser, [response], ct);
        await Send.OkAsync(response, ct);
    }
}