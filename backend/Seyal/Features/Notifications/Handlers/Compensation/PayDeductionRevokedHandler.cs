using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Compensation;

public class PayDeductionRevokedHandler(IServiceScopeFactory scopeFactory,
                                        ILogger<BaseNotificationHandler<PayDeductionRevokedEvent>> logger)
    : BaseNotificationHandler<PayDeductionRevokedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.PayDeductionRevoked;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              PayDeductionRevokedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            PayDeductionRevokedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                Date = ev.Date.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture), ev.RevocationReason
            });
}