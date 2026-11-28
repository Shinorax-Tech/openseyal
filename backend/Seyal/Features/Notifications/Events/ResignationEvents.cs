namespace Seyal.Features.Notifications.Events;

public abstract class ResignationEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid ResignationId { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class ResignationSubmittedEvent : ResignationEvent { }

public class ResignationApprovedEvent : ResignationEvent { }

public class ResignationRejectedEvent : ResignationEvent { }

public class ResignationWithdrawnEvent : ResignationEvent { }

public class ResignationWithdrawalRequestedEvent : ResignationEvent { }

public class ResignationWithdrawalApprovedEvent : ResignationEvent { }

public class ResignationWithdrawalRejectedEvent : ResignationEvent { }