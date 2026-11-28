using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public class ManualPunchUpdatedHandler(IServiceScopeFactory scopeFactory,
                                       ILogger<BaseNotificationHandler<ManualPunchUpdatedEvent>> logger)
    : BaseNotificationHandler<ManualPunchUpdatedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.ManualPunchUpdated;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    ManualPunchUpdatedEvent ev,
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
                                                            ManualPunchUpdatedEvent ev,
                                                            TargetUser target,
                                                            CancellationToken ct)
        => Task.FromResult<object>(
            new
            {
                Date = ev.Date.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
                CheckIn = ev.CheckIn.ToString("hh:mm tt", CultureInfo.InvariantCulture),
                CheckOut = ev.CheckOut?.ToString("hh:mm tt", CultureInfo.InvariantCulture) ?? "Pending"
            });
}