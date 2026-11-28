using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Compensation;

public class SalaryRevisionApprovedHandler(IServiceScopeFactory scopeFactory,
                                           ILogger<BaseNotificationHandler<SalaryRevisionApprovedEvent>> logger)
    : BaseNotificationHandler<SalaryRevisionApprovedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.SalaryRevisionApproved;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              SalaryRevisionApprovedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            SalaryRevisionApprovedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                EffectiveFrom = ev.EffectiveFrom.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
                Status = "Approved"
            });
}