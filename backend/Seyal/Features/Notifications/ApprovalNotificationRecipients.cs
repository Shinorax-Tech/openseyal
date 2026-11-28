using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Notifications.Models;

namespace Seyal.Features.Notifications;

internal static class ApprovalNotificationRecipients
{
    public static Task<List<TargetUser>> ResolveAsync(AppDbContext db,
                                                      ApprovalRequestType type,
                                                      Guid requestId,
                                                      CancellationToken ct)
        => db.RequestApprovalSteps.AsNoTracking().Where(s => s.Round.RequestType == type &&
                                                             s.Round.TargetRequestId == requestId &&
                                                             s.Round.IsCurrent &&
                                                             s.Round.Status == ApprovalRoundStatus.Pending &&
                                                             s.Status == ApprovalStepStatus.Pending)
             .Select(s => new TargetUser(
                 s.OrganizationId,
                 s.ApproverEmployeeId,
                 s.BranchId,
                 s.ApproverEmployee.User.Email,
                 s.ApproverName)).Distinct().ToListAsync(ct);
}