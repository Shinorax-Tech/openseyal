using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public class RegularizationRequestedHandler(IServiceScopeFactory scopes,
                                            ILogger<BaseNotificationHandler<RegularizationRequestedEvent>> logger)
    : RegularizationHandler<RegularizationRequestedEvent>(scopes, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.AttendanceRegularizationRequested;
}