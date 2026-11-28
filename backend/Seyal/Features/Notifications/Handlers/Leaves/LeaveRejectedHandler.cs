using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Leaves;

public class LeaveRejectedHandler(IServiceScopeFactory scopeFactory,
                                  ILogger<BaseNotificationHandler<LeaveRejectedEvent>> logger)
    : BaseNotificationHandler<LeaveRejectedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.LeaveRejected;

    protected override Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                              LeaveRejectedEvent ev,
                                                              CancellationToken ct)
        => TargetSingleEmployeeAsync(dbContext, ev.EmployeeId, ev.BranchId, ct);

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  LeaveRejectedEvent ev,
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
            StartDate = ev.StartDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            EndDate = ev.EndDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            ev.RejectedReason
        };
    }
}