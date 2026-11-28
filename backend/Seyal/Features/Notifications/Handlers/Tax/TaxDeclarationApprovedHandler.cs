using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Tax;

public class TaxDeclarationApprovedHandler(IServiceScopeFactory scopeFactory,
                                           ILogger<BaseNotificationHandler<TaxDeclarationApprovedEvent>> logger)
    : BaseNotificationHandler<TaxDeclarationApprovedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.TaxDeclarationApproved;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              TaxDeclarationApprovedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            TaxDeclarationApprovedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                ev.FiscalYear,
                Status = "Approved"
            });
}