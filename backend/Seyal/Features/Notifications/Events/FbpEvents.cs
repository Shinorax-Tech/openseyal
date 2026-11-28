namespace Seyal.Features.Notifications.Events;

public class FbpDeclarationSubmittedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeclarationId { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
    public decimal TotalAllocated { get; set; }
}

public class FbpDeclarationApprovedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeclarationId { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
}

public class FbpDeclarationRejectedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeclarationId { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
}