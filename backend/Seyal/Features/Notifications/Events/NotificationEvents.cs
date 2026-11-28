namespace Seyal.Features.Notifications.Events;

public sealed class InvitationCancelledEvent : IEvent
{
    public Guid OrganizationId { get; init; }
}