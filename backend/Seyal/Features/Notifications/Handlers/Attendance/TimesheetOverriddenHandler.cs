using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public class TimesheetOverriddenHandler(IServiceScopeFactory scopeFactory,
                                        ILogger<BaseNotificationHandler<TimesheetOverriddenEvent>> logger)
    : BaseNotificationHandler<TimesheetOverriddenEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.TimesheetOverridden;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    TimesheetOverriddenEvent ev,
                                                                    CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .Include(e => e.User)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == ev.EmployeeId, ct);

        if (employee == null)
            return [];

        return
        [
            new(
                employee.OrganizationId,
                employee.Id,
                ev.BranchId,
                employee.User.Email,
                $"{employee.User.FirstName} {employee.User.LastName}")
        ];
    }

    protected override Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                            TimesheetOverriddenEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                Date = ev.Date.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
                Status = ev.Status.ToString(),
                HoursObserved = ev.HoursObserved?.ToString("F2", CultureInfo.InvariantCulture) ?? "N/A"
            });
}