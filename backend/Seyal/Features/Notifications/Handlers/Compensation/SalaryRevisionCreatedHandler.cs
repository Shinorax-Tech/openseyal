using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Compensation;

public class SalaryRevisionCreatedHandler(IServiceScopeFactory scopeFactory,
                                          ILogger<BaseNotificationHandler<SalaryRevisionCreatedEvent>> logger)
    : BaseNotificationHandler<SalaryRevisionCreatedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.SalaryRevisionCreated;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    SalaryRevisionCreatedEvent ev,
                                                                    CancellationToken ct)
    {
        // Target users with Payroll Approve permissions (Reviewers)
        var approvers = await dbContext.UserRoles
                                       .Include(ur => ur.User).ThenInclude(u => u.Employee)
                                       .Where(ur => ur.Role.OrganizationId == ev.OrganizationId &&
                                                    (ur.BranchId == null || ur.BranchId == ev.BranchId) &&
                                                    ur.Role.Permissions.Any(p
                                                        => p.PermissionName == AppPermissions.PayrollApprove) &&
                                                    ur.User.Employee != null)
                                       .Select(ur => ur.User.Employee!)
                                       .Distinct()
                                       .ToListAsync(ct);

        return approvers.Select(e =>
                            new TargetUser(
                                e.OrganizationId,
                                e.Id,
                                e.BranchId,
                                e.User.Email,
                                $"{e.User.FirstName} {e.User.LastName}"))
                        .ToList();
    }

    protected override async Task<object> GetTemplatePayloadAsync(AppDbContext dbContext,
                                                                  SalaryRevisionCreatedEvent ev,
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
            EffectiveFrom = ev.EffectiveFrom.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture)
        };
    }
}