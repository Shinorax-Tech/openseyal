using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class TimeSheet : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    public decimal HoursWorked { get; set; } = 0m;
    public decimal? HoursObserved { get; set; }

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Pending;

    [EmployeeHistoryDate]
    public DateOnly Date { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}