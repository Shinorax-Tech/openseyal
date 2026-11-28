using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Attendance;

public abstract class RegularizationHandler<T>(IServiceScopeFactory scopes, ILogger<BaseNotificationHandler<T>> logger)
    : BaseNotificationHandler<T>(scopes, logger) where T : RegularizationEvent
{
    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext db, T ev, CancellationToken ct)
    {
        if (ev is not RegularizationRequestedEvent)
            return await TargetsAsync(db, ev, [ev.EmployeeId], ct);

        return await ApprovalNotificationRecipients.ResolveAsync(
                   db,
                   ApprovalRequestType.AttendanceRegularization,
                   ev.RequestId,
                   ct);
    }

    private static Task<List<TargetUser>> TargetsAsync(AppDbContext db, T ev, Guid[] ids, CancellationToken ct)
        => db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id))
             .Select(e => new TargetUser(
                 ev.OrganizationId,
                 e.Id,
                 ev.BranchId,
                 e.User.Email,
                 e.User.FirstName + " " + e.User.LastName)).ToListAsync(ct);

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext db,
                                                                  T ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var name = await db.Employees.Where(e => e.Id == ev.EmployeeId)
                           .Select(e => e.User.FirstName + " " + e.User.LastName).SingleOrDefaultAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(ev.Timezone);

        return new
        {
            EmployeeName = name ?? target.FullName,
            ev.RequestId,
            Date = ev.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            CheckIn = TimeZoneInfo.ConvertTimeFromUtc(ev.CheckIn, zone).ToString(
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture),
            CheckOut = ev.CheckOut.HasValue
                           ? TimeZoneInfo.ConvertTimeFromUtc(ev.CheckOut.Value, zone).ToString(
                               "yyyy-MM-dd HH:mm",
                               CultureInfo.InvariantCulture)
                           : "Pending",
            ev.Timezone,
            ev.Reason,
            ev.RejectedReason
        };
    }
}