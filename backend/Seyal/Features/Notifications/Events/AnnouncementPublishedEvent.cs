namespace Seyal.Features.Notifications.Events;

public sealed record AnnouncementPublishedEvent(Guid OrganizationId, Guid AnnouncementId) : IEvent;