using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationWithdrawalApprovedHandler(IServiceScopeFactory factory,
                                                  ILogger<BaseNotificationHandler<ResignationWithdrawalApprovedEvent>>
                                                      logger)
    : ResignationNotificationHandler<ResignationWithdrawalApprovedEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationWithdrawalApproved;
    protected override bool NotifyReviewers => true;
    protected override bool NotifyEmployee => true;
}