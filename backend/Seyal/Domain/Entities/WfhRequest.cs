using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class WfhRequest : ApprovalRequestBase
{
    [EmployeeHistoryDate]
    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public bool IsHalfDay { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    public List<WfhRequestAllocation> Allocations { get; set; } = [];
}