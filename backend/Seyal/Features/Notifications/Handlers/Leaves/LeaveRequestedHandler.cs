using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Leaves;

public class LeaveRequestedHandler(IServiceScopeFactory scopeFactory,
                                   ILogger<BaseNotificationHandler<LeaveRequestedEvent>> logger)
    : BaseNotificationHandler<LeaveRequestedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.LeaveRequested;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    LeaveRequestedEvent ev,
                                                                    CancellationToken ct)
        => await ApprovalNotificationRecipients.ResolveAsync(
               dbContext,
               ApprovalRequestType.Leave,
               ev.LeaveRequestId,
               ct);

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  LeaveRequestedEvent ev,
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
            StartDate = ev.StartDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            EndDate = ev.EndDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            ev.TotalDays,
            Type = ev.Type.ToString()
        };
    }
}