using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;

namespace Seyal.Features.Notifications.Services;

internal sealed record NotificationTarget(NotificationCategory Category,
                                          string? EntityType,
                                          Guid? EntityId,
                                          string? ActionUrl,
                                          Guid? ActorEmployeeId = null,
                                          string? DeduplicationKey = null)
{
    public static async Task<NotificationTarget> ResolveAsync(AppDbContext db,
                                                              IEvent message,
                                                              NotificationEventType eventType,
                                                              CancellationToken ct)
    {
        var (entityType, entityId) = Entity(message);
        var (category, actionUrl) = Presentation(eventType, entityId);
        var target = new NotificationTarget(category, entityType, entityId, actionUrl);
        var approvalType = ApprovalType(eventType);

        if (approvalType.HasValue)
        {
            var purpose = message is ResignationWithdrawalRequestedEvent
                              ? ApprovalPurpose.Withdrawal
                              : ApprovalPurpose.Submission;
            var round = await db.ApprovalRounds.AsNoTracking()
                                .Where(r => r.RequestType == approvalType &&
                                            r.TargetRequestId == target.EntityId &&
                                            r.Purpose == purpose &&
                                            r.IsCurrent &&
                                            r.Status == ApprovalRoundStatus.Pending)
                                .Select(r => new { r.Id, r.EmployeeId }).SingleOrDefaultAsync(ct);

            if (round != null)
            {
                return new(
                    NotificationCategory.Approvals,
                    "ApprovalRound",
                    round.Id,
                    $"/approvals?approvalId={round.Id}",
                    round.EmployeeId,
                    $"{eventType}:{round.Id}");
            }
        }

        return message is LeaveApprovedEvent or
                          LeaveRejectedEvent or
                          LeaveCancelledEvent or
                          RegularizationApprovedEvent or
                          RegularizationRejectedEvent or
                          SessionAutoClockedOutEvent or
                          PayDeductionCreatedEvent or
                          PayDeductionRevokedEvent
                   ? target with { DeduplicationKey = $"{eventType}:{target.EntityId}" }
                   : target;
    }

    public NotificationTarget ForRecipient(IEvent message, Guid employeeId)
    {
        if (message is not ResignationEvent e || e.EmployeeId != employeeId)
            return this;

        var self = this with { ActionUrl = $"/my-profile?myResignation={e.ResignationId}" };

        return e is ResignationWithdrawalRequestedEvent
                   ? self with { Category = NotificationCategory.CoreHR, ActorEmployeeId = null }
                   : self;
    }

    public static (NotificationCategory Category, string? ActionUrl) ForSample(NotificationEventType type)
    {
        var presentation = Presentation(type);

        if (ApprovalType(type).HasValue)
            return (NotificationCategory.Approvals, presentation.ActionUrl);

        return type is NotificationEventType.ResignationApproved or
                       NotificationEventType.ResignationRejected or
                       NotificationEventType.ResignationWithdrawalApproved or
                       NotificationEventType.ResignationWithdrawalRejected
                   ? (NotificationCategory.CoreHR, "/my-profile")
                   : presentation;
    }

    public static (NotificationCategory Category, string? ActionUrl) Presentation(NotificationEventType type,
        Guid? id = null)
        => type switch
        {
            NotificationEventType.LeaveRequested => (NotificationCategory.Leave, "/approvals?requestType=Leave"),
            NotificationEventType.LeaveCancelled => (NotificationCategory.Leave,
                                                     id.HasValue
                                                         ? $"/approvals?requestType=Leave&inspect=leaveRequest%3A{id}"
                                                         : "/approvals?requestType=Leave"),
            NotificationEventType.LeaveApproved or NotificationEventType.LeaveRejected
                => (NotificationCategory.Leave, "/leaves/my-leaves?tab=requests"),
            NotificationEventType.WfhRequested or NotificationEventType.WfhCancelled
                => (NotificationCategory.Attendance, "/approvals?requestType=Wfh"),
            NotificationEventType.WfhApproved or NotificationEventType.WfhRejected
                => (NotificationCategory.Attendance, id.HasValue
                                                         ? $"/attendance/me?section=wfh&myWfhRequest={id}"
                                                         : "/attendance/me?section=wfh"),
            NotificationEventType.AttendanceRegularizationRequested
                => (NotificationCategory.Attendance, "/approvals?requestType=AttendanceRegularization"),
            NotificationEventType.AttendanceRegularizationApproved or
                NotificationEventType.AttendanceRegularizationRejected
                => (NotificationCategory.Attendance, "/attendance/regularizations"),
            NotificationEventType.ManualPunchCreated or
                NotificationEventType.ManualPunchUpdated or
                NotificationEventType.ManualPunchDeleted or
                NotificationEventType.TimesheetOverridden or
                NotificationEventType.SessionAutoClockedOut
                => (NotificationCategory.Attendance, "/attendance/me?section=calendar"),
            NotificationEventType.EmployeeTerminated or NotificationEventType.EmployeeRestored
                => (NotificationCategory.CoreHR, id.HasValue ? $"/employees?inspect=employee%3A{id}" : "/employees"),
            NotificationEventType.ReimbursementSubmitted
                => (NotificationCategory.Payroll, "/approvals?requestType=ReimbursementClaim"),
            NotificationEventType.ReimbursementApproved or NotificationEventType.ReimbursementRejected
                => (NotificationCategory.Payroll, "/reimbursements"),
            NotificationEventType.FbpDeclarationSubmitted => (NotificationCategory.Payroll, "/fbp/review"),
            NotificationEventType.FbpDeclarationApproved or NotificationEventType.FbpDeclarationRejected
                => (NotificationCategory.Payroll, "/fbp"),
            NotificationEventType.TaxDeclarationSubmitted => (NotificationCategory.Payroll, "/tax-declarations/review"),
            NotificationEventType.TaxDeclarationApproved or NotificationEventType.TaxDeclarationRejected
                => (NotificationCategory.Payroll, "/tax-declarations"),
            NotificationEventType.SalaryRevisionCreated or NotificationEventType.SalaryRevisionRejected
                => (NotificationCategory.Payroll, "/salary-revisions"),
            NotificationEventType.SalaryRevisionApproved => (NotificationCategory.Payroll, "/my-salary"),
            NotificationEventType.PayDeductionCreated or NotificationEventType.PayDeductionRevoked
                => (NotificationCategory.Payroll, null),
            NotificationEventType.PayrollRunPaid => (NotificationCategory.Payroll, "/my-payslips"),
            NotificationEventType.ResignationSubmitted or
                NotificationEventType.ResignationApproved or
                NotificationEventType.ResignationRejected or
                NotificationEventType.ResignationWithdrawn or
                NotificationEventType.ResignationWithdrawalRequested or
                NotificationEventType.ResignationWithdrawalApproved or
                NotificationEventType.ResignationWithdrawalRejected
                => (NotificationCategory.CoreHR, "/approvals?requestType=Resignation"),
            NotificationEventType.AnnouncementPublished => (NotificationCategory.Announcements,
                                                            id.HasValue ? $"/announcements/{id}" : "/announcements"),
            _ => (NotificationCategory.System, null)
        };

    private static ApprovalRequestType? ApprovalType(NotificationEventType type)
        => type switch
        {
            NotificationEventType.LeaveRequested => ApprovalRequestType.Leave,
            NotificationEventType.WfhRequested => ApprovalRequestType.Wfh,
            NotificationEventType.AttendanceRegularizationRequested => ApprovalRequestType.AttendanceRegularization,
            NotificationEventType.ReimbursementSubmitted => ApprovalRequestType.ReimbursementClaim,
            NotificationEventType.ResignationSubmitted or NotificationEventType.ResignationWithdrawalRequested
                => ApprovalRequestType.Resignation,
            _ => null
        };

    private static (string? Type, Guid? Id) Entity(IEvent message)
        => message switch
        {
            LeaveRequestedEvent e => ("LeaveRequest", e.LeaveRequestId),
            LeaveApprovedEvent e => ("LeaveRequest", e.LeaveRequestId),
            LeaveRejectedEvent e => ("LeaveRequest", e.LeaveRequestId),
            LeaveCancelledEvent e => ("LeaveRequest", e.LeaveRequestId),
            WfhEvent e => ("WfhRequest", e.WfhRequestId),
            RegularizationEvent e => ("AttendanceRegularization", e.RequestId),
            ManualPunchCreatedEvent e => ("AttendanceSession", e.SessionId),
            ManualPunchUpdatedEvent e => ("AttendanceSession", e.SessionId),
            SessionAutoClockedOutEvent e => ("AttendanceSession", e.SessionId),
            EmployeeTerminatedEvent e => ("Employee", e.EmployeeId),
            EmployeeRestoredEvent e => ("Employee", e.EmployeeId),
            ReimbursementSubmittedEvent e => ("ReimbursementClaim", e.ClaimId),
            ReimbursementApprovedEvent e => ("ReimbursementClaim", e.ClaimId),
            ReimbursementRejectedEvent e => ("ReimbursementClaim", e.ClaimId),
            FbpDeclarationSubmittedEvent e => ("FbpDeclaration", e.DeclarationId),
            FbpDeclarationApprovedEvent e => ("FbpDeclaration", e.DeclarationId),
            FbpDeclarationRejectedEvent e => ("FbpDeclaration", e.DeclarationId),
            TaxDeclarationSubmittedEvent e => ("TaxDeclaration", e.DeclarationId),
            TaxDeclarationApprovedEvent e => ("TaxDeclaration", e.DeclarationId),
            TaxDeclarationRejectedEvent e => ("TaxDeclaration", e.DeclarationId),
            SalaryRevisionCreatedEvent e => ("SalaryRevision", e.RevisionId),
            SalaryRevisionApprovedEvent e => ("SalaryRevision", e.RevisionId),
            SalaryRevisionRejectedEvent e => ("SalaryRevision", e.RevisionId),
            PayDeductionCreatedEvent e => ("PayDeduction", e.DeductionId),
            PayDeductionRevokedEvent e => ("PayDeduction", e.DeductionId),
            ResignationEvent e => ("Resignation", e.ResignationId),
            _ => (null, null)
        };
}