using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationSubmittedHandler(IServiceScopeFactory factory,
                                         ILogger<BaseNotificationHandler<ResignationSubmittedEvent>> logger)
    : ResignationNotificationHandler<ResignationSubmittedEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationSubmitted;
    protected override bool NotifyReviewers => true;
    protected override bool NotifyEmployee => false;
}