using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Events;

public class LeaveRequestedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveRequestId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public LeaveType Type { get; set; }
}

public class LeaveApprovedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveRequestId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
}

public class LeaveRejectedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveRequestId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string RejectedReason { get; set; } = string.Empty;
}

public class LeaveCancelledEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveRequestId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}