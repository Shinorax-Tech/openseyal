namespace Seyal.Features.Notifications.Events;

public class SalaryRevisionCreatedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid RevisionId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
}

public class SalaryRevisionApprovedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid RevisionId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
}

public class SalaryRevisionRejectedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid RevisionId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
}

public class PayDeductionCreatedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeductionId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Days { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class PayDeductionRevokedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeductionId { get; set; }
    public DateOnly Date { get; set; }
    public string RevocationReason { get; set; } = string.Empty;
}