using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class GetMyPublicHolidaysRequest
{
    [QueryParam]
    public int? Year { get; set; }
}

public class GetMyPublicHolidaysEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser,
                                         TimeProvider timeProvider)
    : Endpoint<GetMyPublicHolidaysRequest, List<PublicHolidayResponse>>
{
    public override void Configure()
    {
        Get("public-holidays/me");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyPublicHolidaysRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var targetYear = req.Year ?? timeProvider.GetUtcNow().Year;

        // Fetch employee's branch to determine applicable regional holidays
        var branchId = await dbContext.Employees
                                      .Where(e => e.Id == employeeId)
                                      .Select(e => e.BranchId)
                                      .FirstOrDefaultAsync(ct);

        var holidays = await dbContext.PublicHolidays
                                      .AsNoTracking()
                                      .Where(h => h.OrganizationId == organizationId &&
                                                  h.Date.Year == targetYear &&
                                                  (h.BranchId == null || h.BranchId == branchId))
                                      .OrderBy(h => h.Date)
                                      .Select(PublicHolidayResponse.Projection)
                                      .ToListAsync(ct);

        await Send.OkAsync(holidays, ct);
    }
}