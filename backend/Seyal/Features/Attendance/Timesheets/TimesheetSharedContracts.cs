using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Timesheets;

[ApiResource("TimeSheets", Operations = ApiOps.Read | ApiOps.Update | ApiOps.BatchUpdate)]
public class TimeSheetResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;

    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }

    [ApiField(Ignore = true)]
    public bool CanEdit { get; set; }

    /// <summary>Stable denial code; null when editing is authorized.</summary>
    [ApiField(Ignore = true)]
    public TimesheetDenialCode? EditDenialReason { get; set; }

    public DateOnly Date { get; set; }
    public decimal HoursWorked { get; set; }
    public decimal? HoursObserved { get; set; }
    public AttendanceStatus Status { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}