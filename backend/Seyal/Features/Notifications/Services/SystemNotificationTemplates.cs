using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Services;

public static class SystemNotificationTemplates
{
    public static (string Subject, string Body) Get(NotificationEventType type)
    {
        return type switch
        {
            NotificationEventType.AnnouncementPublished => ("Announcement: {{ Title }}",
                                                            "<p>{{ Title }}</p><p>A new announcement is available. Open Announcements to read it and acknowledge if requested.</p>"),
            NotificationEventType.AttendanceRegularizationRequested =>
                ("Attendance regularization: {{EmployeeName}}",
                 "{{EmployeeName}} requested attendance correction for {{Date}}: {{CheckIn}} to {{CheckOut}} ({{Timezone}}). {{Reason}}"),
            NotificationEventType.AttendanceRegularizationApproved =>
                ("Attendance regularization approved",
                 "Your attendance correction for {{Date}} was approved: {{CheckIn}} to {{CheckOut}} ({{Timezone}})."),
            NotificationEventType.AttendanceRegularizationRejected =>
                ("Attendance regularization rejected",
                 "Your attendance correction for {{Date}} was rejected. {{RejectedReason}}"),
            NotificationEventType.ResignationSubmitted =>
                ("Resignation submitted: {{EmployeeName}}",
                 "{{EmployeeName}} requested resignation with last working day {{LastWorkingDay}}. {{Reason}}"),
            NotificationEventType.ResignationApproved =>
                ("Resignation approved",
                 "Your resignation was approved. Last working day: {{LastWorkingDay}}. Please coordinate handover with your supervisor."),
            NotificationEventType.ResignationRejected =>
                ("Resignation rejected", "Your resignation was rejected. {{Reason}}"),
            NotificationEventType.ResignationWithdrawn =>
                ("Resignation withdrawn: {{EmployeeName}}", "{{EmployeeName}} withdrew their resignation. {{Reason}}"),
            NotificationEventType.ResignationWithdrawalRequested =>
                ("Resignation withdrawal requested: {{EmployeeName}}",
                 "{{EmployeeName}} requested withdrawal. The exit on {{LastWorkingDay}} remains scheduled until approval. {{Reason}}"),
            NotificationEventType.ResignationWithdrawalApproved =>
                ("Resignation withdrawal approved",
                 "The resignation withdrawal for {{EmployeeName}} was approved and the scheduled exit was removed."),
            NotificationEventType.ResignationWithdrawalRejected =>
                ("Resignation withdrawal rejected",
                 "Your withdrawal was rejected. Last working day remains {{LastWorkingDay}}. {{Reason}}"),
            NotificationEventType.SessionAutoClockedOut =>
                ("Auto Clocked-Out",
                 "Your attendance session for {{Date}} has been automatically clocked out at {{CheckOutTime}} because location tracking was lost."),

            NotificationEventType.LeaveRequested =>
                ("Leave Request: {{EmployeeName}}",
                 "{{EmployeeName}} has requested {{TotalDays}} days of {{Type}} leave from {{StartDate}} to {{EndDate}}."),

            NotificationEventType.LeaveApproved =>
                ("Leave Approved",
                 "Your leave request for {{TotalDays}} days starting {{StartDate}} has been approved."),

            NotificationEventType.LeaveRejected =>
                ("Leave Rejected",
                 "Your leave request starting {{StartDate}} was rejected. Reason: {{RejectedReason}}"),

            NotificationEventType.WfhRequested =>
                ("WFH Request: {{EmployeeName}}",
                 "{{EmployeeName}} requested {{TotalDays}} WFH days from {{StartDate}} to {{EndDate}}."),
            NotificationEventType.WfhApproved =>
                ("WFH Approved", "Your WFH request from {{StartDate}} to {{EndDate}} was approved."),
            NotificationEventType.WfhRejected =>
                ("WFH Rejected", "Your WFH request from {{StartDate}} to {{EndDate}} was rejected. {{RejectedReason}}"),
            NotificationEventType.WfhCancelled =>
                ("WFH Cancelled: {{EmployeeName}}",
                 "{{EmployeeName}} cancelled WFH from {{StartDate}} to {{EndDate}}."),

            NotificationEventType.PayrollRunPaid =>
                ("Payslip Available",
                 "Your payslip has been generated and is now available in the portal."),

            NotificationEventType.ReimbursementSubmitted =>
                ("Reimbursement Claim: {{EmployeeName}}",
                 "{{EmployeeName}} submitted a claim for {{ClaimedAmount}}."),

            NotificationEventType.LeaveCancelled =>
                ("Leave cancelled", "{{EmployeeName}} cancelled a leave request starting {{StartDate}}."),
            NotificationEventType.ManualPunchCreated =>
                ("Manual punch added", "A manual attendance punch was added for {{Date}}."),
            NotificationEventType.ManualPunchUpdated =>
                ("Manual punch updated", "A manual attendance punch was updated for {{Date}}."),
            NotificationEventType.ManualPunchDeleted =>
                ("Manual punch removed", "A manual attendance punch was removed for {{Date}}."),
            NotificationEventType.TimesheetOverridden =>
                ("Timesheet adjusted", "The attendance status for {{Date}} was updated to {{Status}}."),
            NotificationEventType.ReimbursementApproved =>
                ("Reimbursement approved",
                 "Your {{ComponentName | escape}} reimbursement was approved for {{ApprovedAmount}}."),
            NotificationEventType.ReimbursementRejected =>
                ("Reimbursement rejected",
                 "Your {{ComponentName | escape}} reimbursement was rejected."),
            NotificationEventType.FbpDeclarationSubmitted =>
                ("Flexible benefits declaration submitted",
                 "{{EmployeeName | escape}} submitted a flexible benefits declaration for {{FiscalYear | escape}}."),
            NotificationEventType.FbpDeclarationApproved =>
                ("Flexible benefits declaration approved",
                 "Your flexible benefits declaration for {{FiscalYear | escape}} was approved."),
            NotificationEventType.FbpDeclarationRejected =>
                ("Flexible benefits declaration rejected",
                 "Your flexible benefits declaration for {{FiscalYear | escape}} was rejected."),
            NotificationEventType.TaxDeclarationSubmitted =>
                ("Tax declaration submitted",
                 "{{EmployeeName | escape}} submitted a tax declaration for {{FiscalYear | escape}}."),
            NotificationEventType.TaxDeclarationApproved =>
                ("Tax declaration approved", "Your tax declaration for {{FiscalYear | escape}} was approved."),
            NotificationEventType.TaxDeclarationRejected =>
                ("Tax declaration rejected", "Your tax declaration for {{FiscalYear | escape}} was rejected."),
            NotificationEventType.SalaryRevisionCreated =>
                ("Salary revision proposed",
                 "A salary revision for {{EmployeeName | escape}}, effective {{EffectiveFrom}}, is ready for review."),
            NotificationEventType.SalaryRevisionApproved =>
                ("Salary revision approved", "Your salary revision effective {{EffectiveFrom}} was approved."),
            NotificationEventType.SalaryRevisionRejected =>
                ("Salary revision rejected",
                 "The proposed salary revision for {{EmployeeName | escape}}, effective {{EffectiveFrom}}, was rejected."),
            NotificationEventType.PayDeductionCreated =>
                ("Pay deduction recorded", "A pay deduction covering {{Days}} days was recorded for {{Date}}."),
            NotificationEventType.PayDeductionRevoked =>
                ("Pay deduction revoked", "The pay deduction recorded for {{Date}} was revoked."),
            NotificationEventType.EmployeeTerminated =>
                ("Employee separation finalized", "The separation of {{EmployeeName}} was finalized."),
            NotificationEventType.EmployeeRestored =>
                ("Employee profile restored", "The employee profile for {{EmployeeName}} was restored."),

            _ => ("System Notification", "A new system event has occurred regarding your profile.")
        };
    }
}