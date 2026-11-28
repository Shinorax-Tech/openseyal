namespace Seyal.Features.Notifications.Events;

public class EmployeeInvitedEvent : IBranchNotificationEvent
{
    public string Email { get; set; } = string.Empty;
    public List<Guid> RoleIds { get; set; } = [];
    public Guid InvitedById { get; set; }
    public string? EmployeeCode { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid BranchId { get; set; }
}

public class EmployeeTerminatedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class EmployeeRestoredEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
}