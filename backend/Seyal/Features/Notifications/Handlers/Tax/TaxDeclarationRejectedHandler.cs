using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Tax;

public class TaxDeclarationRejectedHandler(IServiceScopeFactory scopeFactory,
                                           ILogger<BaseNotificationHandler<TaxDeclarationRejectedEvent>> logger)
    : BaseNotificationHandler<TaxDeclarationRejectedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.TaxDeclarationRejected;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              TaxDeclarationRejectedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            TaxDeclarationRejectedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                ev.FiscalYear,
                Status = "Rejected/Pending Updates"
            });
}