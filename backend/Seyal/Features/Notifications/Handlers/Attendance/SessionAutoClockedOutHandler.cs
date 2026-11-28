using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public class SessionAutoClockedOutHandler(IServiceScopeFactory scopeFactory,
                                          ILogger<BaseNotificationHandler<SessionAutoClockedOutEvent>> logger)
    : BaseNotificationHandler<SessionAutoClockedOutEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.SessionAutoClockedOut;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    SessionAutoClockedOutEvent ev,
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

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  SessionAutoClockedOutEvent ev,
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
            EmployeeCode = emp?.EmployeeCode ?? string.Empty,
            Date = ev.Date.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            CheckOutTime = ev.CheckOut.ToString("hh:mm tt", CultureInfo.InvariantCulture)
        };
    }
}