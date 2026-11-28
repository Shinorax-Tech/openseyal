using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Wfh;

public class WfhCancelledHandler(IServiceScopeFactory s, ILogger<BaseNotificationHandler<WfhCancelledEvent>> l)
    : WfhHandler<WfhCancelledEvent>(s, l)
{
    protected override NotificationEventType EventType => NotificationEventType.WfhCancelled;
    protected override bool NotifyManager => true;
}