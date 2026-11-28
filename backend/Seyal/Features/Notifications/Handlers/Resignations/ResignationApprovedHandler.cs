using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public class ResignationApprovedHandler(IServiceScopeFactory factory,
                                        ILogger<BaseNotificationHandler<ResignationApprovedEvent>> logger)
    : ResignationNotificationHandler<ResignationApprovedEvent>(factory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ResignationApproved;
    protected override bool NotifyReviewers => false;
    protected override bool NotifyEmployee => true;
}