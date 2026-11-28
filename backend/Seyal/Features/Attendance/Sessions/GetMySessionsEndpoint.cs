using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class GetMySessionsRequest : GridifyQuery { }

public class GetMySessionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetMySessionsRequest, Paging<SessionResponse>>
{
    public override void Configure()
    {
        Get("attendance/sessions/me");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMySessionsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.AttendanceSessions.AuthorizeScope(currentUser, "", true)
                             .AsNoTracking()
                             .Where(s => s.EmployeeId == currentUser.EmployeeId);

        var result = await query
                           .Select(s => new SessionResponse
                           {
                               DeletedAt = s.DeletedAt,
                               Id = s.Id,
                               EmployeeId = s.EmployeeId,
                               EmployeeCode = s.Employee.EmployeeCode,
                               EmployeeName = s.Employee.User.FirstName + " " + s.Employee.User.LastName,
                               BranchId = s.BranchId,
                               BranchName = s.BranchName,
                               DepartmentId = s.DepartmentId,
                               DepartmentName = s.DepartmentName,
                               Date = s.Date,
                               CheckIn = s.CheckIn,
                               CheckOut = s.CheckOut,
                               TotalMinutes = s.TotalMinutes,
                               ConcurrencyToken = s.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await SessionAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, result.Data, ct);
        await Send.OkAsync(result, ct);
    }
}