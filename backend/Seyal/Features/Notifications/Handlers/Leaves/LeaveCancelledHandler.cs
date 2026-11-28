using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Leaves;

public class LeaveCancelledHandler(IServiceScopeFactory scopeFactory,
                                   ILogger<BaseNotificationHandler<LeaveCancelledEvent>> logger)
    : BaseNotificationHandler<LeaveCancelledEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.LeaveCancelled;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    LeaveCancelledEvent ev,
                                                                    CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == ev.EmployeeId, ct);

        if (employee == null)
            return [];

        var targetIds = new HashSet<Guid>();

        if (await dbContext.EmployeeSupervisors.AnyAsync(s => s.EmployeeId == employee.Id, ct))
        {
            targetIds.UnionWith(
                await dbContext.EmployeeSupervisors.Where(s => s.EmployeeId == employee.Id).Select(s => s.SupervisorId)
                               .ToListAsync(ct));
        }
        else
        {
            var hrUserRoles = await dbContext.UserRoles
                                             .Include(ur => ur.User).ThenInclude(u => u.Employee)
                                             .Where(ur =>
                                                 ur.Role.OrganizationId == ev.OrganizationId &&
                                                 (ur.BranchId == null || ur.BranchId == ev.BranchId) &&
                                                 ur.Role.Permissions.Any(p
                                                     => p.PermissionName == AppPermissions.LeavesApprove) &&
                                                 ur.User.Employee != null)
                                             .AsNoTracking()
                                             .ToListAsync(ct);

            foreach (var ur in hrUserRoles)
                targetIds.Add(ur.User.Employee!.Id);
        }

        if (targetIds.Count == 0)
            return [];

        return await dbContext.Employees
                              .Include(e => e.User)
                              .Where(e => targetIds.Contains(e.Id))
                              .Select(e =>
                                  new TargetUser(
                                      e.OrganizationId,
                                      e.Id,
                                      e.BranchId,
                                      e.User.Email,
                                      $"{e.User.FirstName} {e.User.LastName}"))
                              .ToListAsync(ct);
    }

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  LeaveCancelledEvent ev,
                                                                  TargetUser target,
                                                                  CancellationToken ct)
    {
        var employeeName = await dbContext.Employees
                                          .Where(e => e.Id == ev.EmployeeId)
                                          .Select(e => e.User.FirstName + " " + e.User.LastName)
                                          .FirstOrDefaultAsync(ct);

        return new
        {
            EmployeeName = employeeName,
            StartDate = ev.StartDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
            EndDate = ev.EndDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture)
        };
    }
}