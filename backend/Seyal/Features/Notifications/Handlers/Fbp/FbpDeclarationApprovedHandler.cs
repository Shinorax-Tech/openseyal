using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Fbp;

public class FbpDeclarationApprovedHandler(IServiceScopeFactory scopeFactory,
                                           ILogger<BaseNotificationHandler<FbpDeclarationApprovedEvent>> logger)
    : BaseNotificationHandler<FbpDeclarationApprovedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.FbpDeclarationApproved;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              FbpDeclarationApprovedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            FbpDeclarationApprovedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                ev.FiscalYear,
                Status = "Approved"
            });
}