using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Productivity;

public class GetDailyProductivityRequest
{
    public Guid Id { get; set; }
}

public class GetDailyProductivityEndpoint(AppDbContext dbContext,
                                          ICurrentUserService currentUserService)
    : Endpoint<GetDailyProductivityRequest, DailyProductivityLogResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<ProductivityGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetDailyProductivityRequest req, CancellationToken ct)
    {
        var employeeId = currentUserService.EmployeeId;

        if (employeeId == null)
            throw new ApiException(400, "Unauthorized");

        var log = await dbContext.DailyProductivityLogs.AuthorizeScope(
                                     currentUserService,
                                     AppPermissions.AttendanceRead,
                                     true,
                                     true)
                                 .Include(p => p.Employee).ThenInclude(e => e.User)
                                 .Include(p => p.Employee).ThenInclude(e => e.Department)
                                 .Include(p => p.Employee).ThenInclude(e => e.Branch)
                                 .AsNoTracking()
                                 .FirstOrDefaultAsync(p => p.Id == req.Id, ct);

        if (log == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var response = new DailyProductivityLogResponse
        {
            Id = log.Id,
            EmployeeId = log.EmployeeId,
            EmployeeCode = log.Employee.EmployeeCode,
            EmployeeName = log.Employee.User.FirstName + " " + log.Employee.User.LastName,
            BranchId = log.BranchId,
            BranchName = log.BranchName,
            DepartmentId = log.DepartmentId,
            DepartmentName = log.DepartmentName ?? "",
            Date = log.Date,
            TotalTrackedSeconds = log.TotalTrackedSeconds,
            TotalIdleSeconds = log.TotalIdleSeconds,
            ActiveSeconds = log.TotalTrackedSeconds > log.TotalIdleSeconds
                                ? log.TotalTrackedSeconds - log.TotalIdleSeconds
                                : 0,
            FocusPercentage = log.TotalTrackedSeconds > 0
                                  ? (int)((long)(log.TotalTrackedSeconds - log.TotalIdleSeconds) *
                                          100 /
                                          log.TotalTrackedSeconds)
                                  : 100,
            AppUsage = log.AppUsage,
            IdlePeriods = log.IdlePeriods,
            CreatedAt = log.CreatedAt,
            ConcurrencyToken = log.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}