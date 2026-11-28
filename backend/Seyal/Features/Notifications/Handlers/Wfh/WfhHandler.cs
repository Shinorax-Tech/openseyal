using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Wfh;

public abstract class WfhHandler<T>(IServiceScopeFactory scopes,
                                    ILogger<BaseNotificationHandler<T>> logger)
    : BaseNotificationHandler<T>(scopes, logger)
    where T : WfhEvent
{
    protected virtual bool NotifyManager => false;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext db, T ev, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == ev.EmployeeId, ct);

        if (employee == null)
            return [];

        if (!NotifyManager)
        {
            return await db.Employees.AsNoTracking().Where(e => e.Id == ev.EmployeeId)
                           .Select(e => new TargetUser(
                               e.OrganizationId,
                               e.Id,
                               e.BranchId,
                               e.User.Email,
                               e.User.FirstName + " " + e.User.LastName)).ToListAsync(ct);
        }

        return await ApprovalNotificationRecipients.ResolveAsync(db, ApprovalRequestType.Wfh, ev.WfhRequestId, ct);
    }

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext db,
                                                                  T ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().Where(e => e.Id == ev.EmployeeId)
                               .Select(e => new { Name = e.User.FirstName + " " + e.User.LastName, e.EmployeeCode })
                               .FirstOrDefaultAsync(ct);

        return new
        {
            EmployeeName = employee?.Name ?? target.FullName,
            EmployeeCode = employee?.EmployeeCode ?? "",
            StartDate = ev.StartDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            EndDate = ev.EndDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture), ev.TotalDays, ev.RejectedReason
        };
    }
}