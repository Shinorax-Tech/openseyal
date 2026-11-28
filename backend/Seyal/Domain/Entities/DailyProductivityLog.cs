using System.ComponentModel.DataAnnotations.Schema;

namespace Seyal.Domain.Entities;

public class DailyProductivityLog : BaseEntity, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    [EmployeeHistoryDate]
    public DateOnly Date { get; set; }

    public int TotalTrackedSeconds { get; set; }

    public int TotalIdleSeconds { get; set; }

    [Column(TypeName = "jsonb")]
    public Dictionary<string, int> AppUsage { get; set; } = new();

    [Column(TypeName = "jsonb")]
    public List<IdlePeriodRecord> IdlePeriods { get; set; } = new();

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public Guid OrganizationId { get; set; }
}