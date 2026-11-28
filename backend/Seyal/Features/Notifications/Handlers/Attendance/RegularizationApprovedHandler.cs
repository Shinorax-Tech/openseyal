using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public class RegularizationApprovedHandler(IServiceScopeFactory scopes,
                                           ILogger<BaseNotificationHandler<RegularizationApprovedEvent>> logger)
    : RegularizationHandler<RegularizationApprovedEvent>(scopes, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.AttendanceRegularizationApproved;
}