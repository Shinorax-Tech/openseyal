using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Events;

public class ManualPunchCreatedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid SessionId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
}

public class ManualPunchUpdatedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid SessionId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
}

public class ManualPunchDeletedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public DateOnly Date { get; set; }
}

public class TimesheetOverriddenEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public decimal? HoursObserved { get; set; }
}

public class SessionAutoClockedOutEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid SessionId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckOut { get; set; }
}

public abstract class RegularizationEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid RequestId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public string Timezone { get; set; } = "UTC";
    public string Reason { get; set; } = "";
    public string? RejectedReason { get; set; }
}

public class RegularizationRequestedEvent : RegularizationEvent { }

public class RegularizationApprovedEvent : RegularizationEvent { }

public class RegularizationRejectedEvent : RegularizationEvent { }