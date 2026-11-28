using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications.Handlers.Tax;

public class TaxDeclarationSubmittedHandler(IServiceScopeFactory scopeFactory,
                                            ILogger<BaseNotificationHandler<TaxDeclarationSubmittedEvent>> logger)
    : BaseNotificationHandler<TaxDeclarationSubmittedEvent>(scopeFactory, logger)
{
    protected override NotificationEventType EventType => NotificationEventType.TaxDeclarationSubmitted;

    protected override async Task<List<TargetUser>> GetTargetsAsync(AppDbContext dbContext,
                                                                    TaxDeclarationSubmittedEvent ev,
                                                                    CancellationToken ct)
    {
        var approvers = await dbContext.UserRoles
                                       .Include(ur => ur.User).ThenInclude(u => u.Employee)
                                       .Where(ur => ur.Role.OrganizationId == ev.OrganizationId &&
                                                    (ur.BranchId == null || ur.BranchId == ev.BranchId) &&
                                                    ur.Role.Permissions.Any(p
                                                        => p.PermissionName == AppPermissions.TaxDeclarationsApprove) &&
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
                                                                  TaxDeclarationSubmittedEvent ev,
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
            ev.FiscalYear,
            TaxRegime = ev.TaxRegime.ToString().Replace("_", " ")
        };
    }
}