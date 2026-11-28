using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Fbp;

public class FbpDeclarationRejectedHandler(IServiceScopeFactory scopeFactory,
                                           ILogger<BaseNotificationHandler<FbpDeclarationRejectedEvent>> logger)
    : BaseNotificationHandler<FbpDeclarationRejectedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.FbpDeclarationRejected;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              FbpDeclarationRejectedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            FbpDeclarationRejectedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                ev.FiscalYear,
                Status = "Rejected"
            });
}