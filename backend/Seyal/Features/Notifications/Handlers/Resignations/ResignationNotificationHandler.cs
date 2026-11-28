using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Resignations;

public abstract class ResignationNotificationHandler<T>(IServiceScopeFactory factory,
                                                        ILogger<BaseNotificationHandler<T>> logger)
    : BaseNotificationHandler<T>(factory, logger) where T : ResignationEvent
{
    protected virtual bool NotifyReviewers => false;
    protected virtual bool NotifyEmployee => true;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext db, T ev, CancellationToken ct)
    {
        var employee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.Id == ev.EmployeeId, ct);

        if (employee == null)
            return [];

        var ids = new HashSet<Guid>();
        if (NotifyEmployee)
            ids.Add(employee.Id);

        if (NotifyReviewers)
        {
            var reviewers = await ApprovalNotificationRecipients.ResolveAsync(
                                db,
                                ApprovalRequestType.Resignation,
                                ev.ResignationId,
                                ct);
            ids.UnionWith(reviewers.Select(r => r.EmployeeId));
        }

        return await db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id))
                       .Select(e => new TargetUser(
                           e.OrganizationId,
                           e.Id,
                           ev.BranchId,
                           e.User.Email,
                           e.User.FirstName + " " + e.User.LastName)).ToListAsync(ct);
    }

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext db,
                                                                  T ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var name = await db.Employees.Where(e => e.Id == ev.EmployeeId)
                           .Select(e => e.User.FirstName + " " + e.User.LastName).SingleAsync(ct);

        return new
        {
            EmployeeName = name,
            LastWorkingDay = ev.LastWorkingDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ev.Reason,
            ev.ResignationId
        };
    }
}