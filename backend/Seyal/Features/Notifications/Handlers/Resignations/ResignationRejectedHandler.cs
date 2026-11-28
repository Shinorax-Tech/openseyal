using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationRejectedHandler(IServiceScopeFactory factory,
                                        ILogger<BaseNotificationHandler<ResignationRejectedEvent>> logger)
    : ResignationNotificationHandler<ResignationRejectedEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationRejected;
    protected override bool NotifyReviewers => false;
    protected override bool NotifyEmployee => true;
}