using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Wfh;

public class WfhRequestedHandler(IServiceScopeFactory s, ILogger<BaseNotificationHandler<WfhRequestedEvent>> l)
    : WfhHandler<WfhRequestedEvent>(s, l)
{
    protected override NotificationEventType EventType => NotificationEventType.WfhRequested;
    protected override bool NotifyManager => true;
}