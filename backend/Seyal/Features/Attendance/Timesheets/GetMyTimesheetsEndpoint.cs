using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

public class GetMyTimesheetsRequest : GridifyQuery { }

public class GetMyTimesheetsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMyTimesheetsRequest, Paging<TimeSheetResponse>>
{
    public override void Configure()
    {
        Get("attendance/timesheets/me");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyTimesheetsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.TimeSheets.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(t => t.EmployeeId == currentUser.EmployeeId);

        var result = await query
                           .Select(t => new TimeSheetResponse
                           {
                               DeletedAt = t.DeletedAt,
                               Id = t.Id,
                               EmployeeId = t.EmployeeId,
                               EmployeeCode = t.Employee.EmployeeCode,
                               EmployeeName = t.Employee.User.FirstName + " " + t.Employee.User.LastName,
                               BranchId = t.BranchId,
                               BranchName = t.BranchName,
                               DepartmentId = t.DepartmentId,
                               DepartmentName = t.DepartmentName,
                               Date = t.Date,
                               HoursWorked = t.HoursWorked,
                               HoursObserved = t.HoursObserved,
                               Status = t.Status,
                               ConcurrencyToken = t.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await TimesheetAccess.PopulateCapabilitiesAsync(dbContext, currentUser, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}