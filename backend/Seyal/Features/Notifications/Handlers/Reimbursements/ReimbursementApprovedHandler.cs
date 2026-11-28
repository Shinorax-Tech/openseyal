using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Reimbursements;

public class ReimbursementApprovedHandler(IServiceScopeFactory scopeFactory,
                                          ILogger<BaseNotificationHandler<ReimbursementApprovedEvent>> logger)
    : BaseNotificationHandler<ReimbursementApprovedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ReimbursementApproved;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              ReimbursementApprovedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            ReimbursementApprovedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                ev.ComponentName,
                ApprovedAmount = ev.ApprovedAmount.ToString("N2", CultureInfo.InvariantCulture)
            });
}