using System.Globalization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

public class UpdateTimeSheetRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public AttendanceStatus Status { get; set; }
    public decimal? HoursObserved { get; set; }
}

public class UpdateTimeSheetValidator : Validator<UpdateTimeSheetRequest>
{
    public UpdateTimeSheetValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid attendance status.");

        RuleFor(x => x.HoursObserved)
            .GreaterThanOrEqualTo(0).When(x => x.HoursObserved.HasValue)
            .WithMessage("Observed hours cannot be negative.")
            .LessThanOrEqualTo(24).When(x => x.HoursObserved.HasValue)
            .WithMessage("Observed hours cannot exceed 24 in a single day.");
    }
}

public class UpdateTimeSheetEndpoint(AppDbContext dbContext,
                                     ICurrentUserService currentUser,
                                     IAuditLoggerService auditLogger)
    : Endpoint<UpdateTimeSheetRequest, TimeSheetResponse, UpdateTimeSheetMapper>
{
    public override void Configure()
    {
        Patch("attendance/timesheets/{id}");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateTimeSheetRequest req, CancellationToken ct)
    {
        var timeSheet = await dbContext.TimeSheets.Editable(currentUser)
                                       .Include(t => t.Employee).ThenInclude(e => e.User)
                                       .Include(t => t.Employee.Branch)
                                       .Include(t => t.Employee.Department)
                                       .FirstOrDefaultAsync(t => t.Id == req.Id, ct);

        if (timeSheet == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(timeSheet, req.IfMatch);

        var oldStatus = timeSheet.Status;
        var oldHours = timeSheet.HoursObserved;

        Map.UpdateEntity(req, timeSheet);

        auditLogger.LogAction<TimeSheet>(
            timeSheet.Id,
            AuditActionType.Custom,
            $"Timesheet Override: Status changed from {oldStatus} to {req.Status}. Observed Hours changed from {oldHours?.ToString(CultureInfo.InvariantCulture) ?? "None"} to {req.HoursObserved?.ToString(CultureInfo.InvariantCulture) ?? "None"}.");

        await dbContext.SaveChangesAsync(ct);

        await new TimesheetOverriddenEvent
        {
            OrganizationId = timeSheet.OrganizationId,
            BranchId = timeSheet.BranchId,
            EmployeeId = timeSheet.EmployeeId,
            Date = timeSheet.Date,
            Status = timeSheet.Status,
            HoursObserved = timeSheet.HoursObserved
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(timeSheet);
        await TimesheetAccess.PopulateCapabilitiesAsync(dbContext, currentUser, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateTimeSheetMapper : Mapper<UpdateTimeSheetRequest, TimeSheetResponse, TimeSheet>
{
    public override TimeSheet UpdateEntity(UpdateTimeSheetRequest r, TimeSheet timeSheet)
    {
        timeSheet.Status = r.Status;
        timeSheet.HoursObserved = r.HoursObserved;

        return timeSheet;
    }

    public override TimeSheetResponse FromEntity(TimeSheet e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            Date = e.Date,
            HoursWorked = e.HoursWorked,
            HoursObserved = e.HoursObserved,
            Status = e.Status,
            ConcurrencyToken = e.xmin.ToString()
        };
}