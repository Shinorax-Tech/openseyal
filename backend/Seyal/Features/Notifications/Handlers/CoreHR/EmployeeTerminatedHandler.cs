using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.CoreHR;

public class EmployeeTerminatedHandler(IServiceScopeFactory scopeFactory,
                                       ILogger<BaseNotificationHandler<EmployeeTerminatedEvent>> logger)
    : BaseNotificationHandler<EmployeeTerminatedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.EmployeeTerminated;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              EmployeeTerminatedEvent ev,
                                                              CancellationToken ct)
        => TargetSupervisorsAndHrManagersAsync(dbContext, ev.EmployeeId, ev.OrganizationId, ev.BranchId, ct);

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  EmployeeTerminatedEvent ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var emp = await dbContext.Employees
                                 .Where(e => e.Id == ev.EmployeeId)
                                 .Select(e => new { Name = e.User.FirstName + " " + e.User.LastName, e.EmployeeCode })
                                 .FirstOrDefaultAsync(ct);

        return new
        {
            EmployeeName = emp?.Name,
            EmployeeCode = emp?.EmployeeCode ?? string.Empty,
            LastWorkingDay = ev.LastWorkingDay.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            ev.Reason
        };
    }
}