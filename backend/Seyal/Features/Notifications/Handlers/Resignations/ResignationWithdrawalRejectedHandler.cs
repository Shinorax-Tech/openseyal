using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationWithdrawalRejectedHandler(IServiceScopeFactory factory,
                                                  ILogger<BaseNotificationHandler<ResignationWithdrawalRejectedEvent>>
                                                      logger)
    : ResignationNotificationHandler<ResignationWithdrawalRejectedEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationWithdrawalRejected;
    protected override bool NotifyReviewers => false;
    protected override bool NotifyEmployee => true;
}