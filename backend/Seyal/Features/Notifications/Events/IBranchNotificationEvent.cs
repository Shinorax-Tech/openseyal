namespace Seyal.Features.Notifications.Events;

public interface IBranchNotificationEvent : IEvent
{
    Guid OrganizationId { get; }
    Guid BranchId { get; }
}

public abstract class BranchNotificationEvent : IBranchNotificationEvent
{
    public Guid DeliveryId { get; init; } = Guid.CreateVersion7();
    public Guid OrganizationId { get; set; }
    public Guid BranchId { get; set; }
}