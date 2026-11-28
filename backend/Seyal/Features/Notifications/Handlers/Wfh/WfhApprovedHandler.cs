using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Wfh;

public class WfhApprovedHandler(IServiceScopeFactory s, ILogger<BaseNotificationHandler<WfhApprovedEvent>> l)
    : WfhHandler<WfhApprovedEvent>(s, l)
{
    protected override NotificationEventType EventType => NotificationEventType.WfhApproved;
}