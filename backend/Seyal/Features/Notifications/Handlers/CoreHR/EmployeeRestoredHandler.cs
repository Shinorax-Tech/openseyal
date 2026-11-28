using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.CoreHR;

public class EmployeeRestoredHandler(IServiceScopeFactory scopeFactory,
                                     ILogger<BaseNotificationHandler<EmployeeRestoredEvent>> logger)
    : BaseNotificationHandler<EmployeeRestoredEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.EmployeeRestored;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              EmployeeRestoredEvent ev,
                                                              CancellationToken ct)
        => TargetSupervisorsAndHrManagersAsync(dbContext, ev.EmployeeId, ev.OrganizationId, ev.BranchId, ct);

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  EmployeeRestoredEvent ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var emp = await dbContext.Employees
                                 .Where(e => e.Id == ev.EmployeeId)
                                 .Select(e => new { Name = e.User.FirstName + " " + e.User.LastName, e.EmployeeCode })
                                 .FirstOrDefaultAsync(ct);

        return new
        {
            EmployeeName = emp?.Name ?? target.FullName,
            EmployeeCode = emp?.EmployeeCode ?? string.Empty
        };
    }
}