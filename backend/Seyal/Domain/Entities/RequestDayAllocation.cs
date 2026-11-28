namespace Seyal.Domain.Entities;

public class RequestDayAllocation : BaseEntity, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    public Guid? LeaveRequestId { get; set; }
    public Guid? WfhRequestId { get; set; }

    [EmployeeHistoryDate]
    public DateOnly Date { get; set; }

    public decimal Days { get; set; }
    public Employee Employee { get; set; } = null!;
    public LeaveRequest? LeaveRequest { get; set; }
    public WfhRequest? WfhRequest { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
}