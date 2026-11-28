using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class GetSessionsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetSessionsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSessionsRequest, Paging<SessionResponse>>
{
    public override void Configure()
    {
        Get("attendance/sessions");
        Group<AttendanceGroup>();
    }

    public override async Task HandleAsync(GetSessionsRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var query = dbContext.AttendanceSessions.AuthorizeScope(
            currentUser,
            AppPermissions.AttendanceRead,
            true,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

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