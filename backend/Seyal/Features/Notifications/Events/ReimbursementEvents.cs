namespace Seyal.Features.Notifications.Events;

public class ReimbursementSubmittedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid ClaimId { get; set; }
    public decimal ClaimedAmount { get; set; }
    public string ComponentName { get; set; } = string.Empty;
}

public class ReimbursementApprovedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid ClaimId { get; set; }
    public decimal ApprovedAmount { get; set; }
    public string ComponentName { get; set; } = string.Empty;
}

public class ReimbursementRejectedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid ClaimId { get; set; }
    public string ComponentName { get; set; } = string.Empty;
}