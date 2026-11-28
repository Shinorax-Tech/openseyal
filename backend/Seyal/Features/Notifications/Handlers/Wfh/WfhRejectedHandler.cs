using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Wfh;

public class WfhRejectedHandler(IServiceScopeFactory s, ILogger<BaseNotificationHandler<WfhRejectedEvent>> l)
    : WfhHandler<WfhRejectedEvent>(s, l)
{
    protected override NotificationEventType EventType => NotificationEventType.WfhRejected;
}