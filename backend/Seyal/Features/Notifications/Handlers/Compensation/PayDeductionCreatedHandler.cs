using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Compensation;

public class PayDeductionCreatedHandler(IServiceScopeFactory scopeFactory,
                                        ILogger<BaseNotificationHandler<PayDeductionCreatedEvent>> logger)
    : BaseNotificationHandler<PayDeductionCreatedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.PayDeductionCreated;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              PayDeductionCreatedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            PayDeductionCreatedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                Date = ev.Date.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
                Days = ev.Days.ToString("F2", CultureInfo.InvariantCulture),
                ev.Reason
            });
}