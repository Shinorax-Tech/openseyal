using Seyal.Domain.Entities;

namespace Seyal.Features.Attendance.Productivity;

[ApiResource("DailyProductivityLogs", Operations = ApiOps.Read)]
public class DailyProductivityLogResponse
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = null!;

    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string DepartmentName { get; set; } = null!;

    public DateOnly Date { get; set; }
    public int TotalTrackedSeconds { get; set; }
    public int TotalIdleSeconds { get; set; }
    public int ActiveSeconds { get; set; }
    public int FocusPercentage { get; set; }

    [ApiField(TypeOverride = "json", Filterable = false, Sortable = false)]
    public Dictionary<string, int> AppUsage { get; set; } = new();

    [ApiField(TypeOverride = "json", Filterable = false, Sortable = false)]
    public List<IdlePeriodRecord> IdlePeriods { get; set; } = new();

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}