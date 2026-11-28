using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

public class GetTimesheetsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetTimesheetsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetTimesheetsRequest, Paging<TimeSheetResponse>>
{
    public override void Configure()
    {
        Get("attendance/timesheets");
        Group<AttendanceGroup>();
    }

    public override async Task HandleAsync(GetTimesheetsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.TimeSheets.AuthorizeScope(
            currentUser,
            AppPermissions.AttendanceRead,
            true,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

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