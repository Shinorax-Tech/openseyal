using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public class RegularizationRejectedHandler(IServiceScopeFactory scopes,
                                           ILogger<BaseNotificationHandler<RegularizationRejectedEvent>> logger)
    : RegularizationHandler<RegularizationRejectedEvent>(scopes, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.AttendanceRegularizationRejected;
}