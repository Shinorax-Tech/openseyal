using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Productivity;

public class GetMyDailyProductivitiesEndpoint(AppDbContext dbContext,
                                              ICurrentUserService currentUserService)
    : Endpoint<GridifyQuery, Paging<DailyProductivityLogResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<ProductivityGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GridifyQuery req, CancellationToken ct)
    {
        var employeeId = currentUserService.EmployeeId;

        if (employeeId == null)
            throw new ApiException(400, "Unauthorized");

        var query = dbContext.DailyProductivityLogs.AuthorizeScope(currentUserService, "", true)
                             .AsNoTracking()
                             .Where(p => p.EmployeeId == employeeId.Value);

        var projectedQuery = query.Select(log => new DailyProductivityLogResponse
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
        });

        var result = await projectedQuery.GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}