using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Reimbursements;

public class ReimbursementSubmittedHandler(IServiceScopeFactory scopeFactory,
                                           ILogger<BaseNotificationHandler<ReimbursementSubmittedEvent>> logger)
    : BaseNotificationHandler<ReimbursementSubmittedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ReimbursementSubmitted;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    ReimbursementSubmittedEvent ev,
                                                                    CancellationToken ct)
        => await ApprovalNotificationRecipients.ResolveAsync(
               dbContext,
               ApprovalRequestType.ReimbursementClaim,
               ev.ClaimId,
               ct);

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  ReimbursementSubmittedEvent ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var employeeName = await dbContext.Employees
                                          .Where(e => e.Id == ev.EmployeeId)
                                          .Select(e => e.User.FirstName + " " + e.User.LastName)
                                          .FirstOrDefaultAsync(ct);

        return new
        {
            EmployeeName = employeeName,
            ClaimedAmount = ev.ClaimedAmount.ToString("N2", CultureInfo.InvariantCulture),
            ev.ComponentName
        };
    }
}