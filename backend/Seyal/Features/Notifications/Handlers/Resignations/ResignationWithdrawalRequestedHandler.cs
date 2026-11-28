using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationWithdrawalRequestedHandler(IServiceScopeFactory factory,
                                                   ILogger<BaseNotificationHandler<ResignationWithdrawalRequestedEvent>>
                                                       logger)
    : ResignationNotificationHandler<ResignationWithdrawalRequestedEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationWithdrawalRequested;
    protected override bool NotifyReviewers => true;
    protected override bool NotifyEmployee => true;
}