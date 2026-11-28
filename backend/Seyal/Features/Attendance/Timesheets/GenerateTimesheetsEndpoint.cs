using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

public class GenerateTimesheetsRequest
{
    public DateOnly Date { get; set; }
}

public class GenerateTimesheetsResponse
{
    public int GeneratedCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class GenerateTimesheetsEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        IAttendanceTimesheetSyncService timesheetSync,
                                        IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<GenerateTimesheetsRequest, GenerateTimesheetsResponse>
{
    public override void Configure()
    {
        Post("attendance/timesheets/generate");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(GenerateTimesheetsRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var organizationId = currentUser.OrganizationId!.Value;

        // Fetch all employees who were active on the target date
        var employees = await dbContext.Employees.Include(e => e.Shift).Include(e => e.WorkWeekProfile)
                                       .Include(e => e.Branch).ThenInclude(b => b!.WorkWeekProfile)
                                       .Where(e => e.OrganizationId == organizationId &&
                                                   e.JoinedAt <= req.Date &&
                                                   (e.ExitDate == null ||
                                                    e.ExitDate >= req.Date))
                                       .ToListAsync(ct);

        foreach (var employee in employees)
            employee.AssignmentDateOverride = req.Date;
        employees = employees.Where(e
                                 => e.BranchId.HasValue &&
                                    currentUser.CanAccessBranch(e.BranchId.Value, AppPermissions.AttendanceManage))
                             .ToList();

        // Fetch all existing timesheets for this date
        var existingTimesheetEmployeeIds = await dbContext.TimeSheets.AuthorizeScope(
                                                              currentUser,
                                                              AppPermissions.AttendanceManage)
                                                          .Where(t => t.OrganizationId == organizationId &&
                                                                      t.Date == req.Date)
                                                          .Select(t => t.EmployeeId)
                                                          .ToHashSetAsync(ct);

        // Find employees missing a timesheet for this date
        var missingEmployees = employees
                               .Where(e => !existingTimesheetEmployeeIds.Contains(e.Id))
                               .ToList();

        if (missingEmployees.Count == 0)
        {
            await Send.OkAsync(
                new()
                {
                    GeneratedCount = 0,
                    Message = "All timesheets for this date already exist."
                },
                ct);

            return;
        }

        var generatedCount = 0;

        foreach (var emp in missingEmployees.OrderBy(e => e.Id))
        {
            await employeeAssignmentService.LockAsync(organizationId, emp.Id, ct);

            if (!await dbContext.TimeSheets.AnyAsync(t => t.EmployeeId == emp.Id && t.Date == req.Date, ct))
            {
                await timesheetSync.RecalculateDailyTimesheetAsync(organizationId, emp.Id, req.Date, ct);
                generatedCount++;
            }
        }

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await Send.OkAsync(
            new()
            {
                GeneratedCount = generatedCount,
                Message = $"Successfully generated {generatedCount} missing timesheets."
            },
            ct);
    }
}