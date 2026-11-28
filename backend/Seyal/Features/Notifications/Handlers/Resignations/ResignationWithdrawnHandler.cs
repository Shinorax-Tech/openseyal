using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationWithdrawnHandler(IServiceScopeFactory factory,
                                         ILogger<BaseNotificationHandler<ResignationWithdrawnEvent>> logger)
    : ResignationNotificationHandler<ResignationWithdrawnEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationWithdrawn;
    protected override bool NotifyReviewers => true;
    protected override bool NotifyEmployee => true;
}