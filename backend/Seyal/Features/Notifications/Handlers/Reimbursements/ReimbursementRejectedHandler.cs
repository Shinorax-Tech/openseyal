using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Reimbursements;

public class ReimbursementRejectedHandler(IServiceScopeFactory scopeFactory,
                                          ILogger<BaseNotificationHandler<ReimbursementRejectedEvent>> logger)
    : BaseNotificationHandler<ReimbursementRejectedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ReimbursementRejected;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              ReimbursementRejectedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            ReimbursementRejectedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                ev.ComponentName
            });
}