using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum NotificationChannel
{
    [Display(Name = "Email", Description = "Deliver notification via email")]
    Email,

    [Display(Name = "Push API", Description = "Deliver notification via web push or native mobile push API")]
    PushApi,

    [Display(Name = "SMS", Description = "Deliver notification via SMS text message")]
    Sms,

    [Display(Name = "WhatsApp", Description = "Deliver notification via WhatsApp messaging")]
    WhatsApp,

    [Display(Name = "In-App")] InApp
}

public enum NotificationEventType
{
    // Core HR
    [Display(
        Name = "Employee Invited",
        Description = "Triggered when an onboarding invitation is issued to a new employee")]
    EmployeeInvited,

    [Display(
        Name = "Employee Terminated",
        Description = "Triggered when an employee separation or termination is finalized")]
    EmployeeTerminated,

    [Display(
        Name = "Employee Restored",
        Description = "Triggered when an inactive or soft-deleted employee profile is reinstated")]
    EmployeeRestored,

    // Attendance
    [Display(
        Name = "Manual Punch Created",
        Description = "Triggered when a manual attendance check-in or check-out is submitted")]
    ManualPunchCreated,

    [Display(
        Name = "Manual Punch Updated",
        Description = "Triggered when an existing manual attendance punch is modified")]
    ManualPunchUpdated,

    [Display(Name = "Manual Punch Deleted", Description = "Triggered when a manual attendance punch is removed")]
    ManualPunchDeleted,

    [Display(
        Name = "Timesheet Overridden",
        Description = "Triggered when attendance timesheet hours or statuses are manually overridden by HR")]
    TimesheetOverridden,

    [Display(
        Name = "Session Auto Clocked-Out",
        Description = "Triggered when an open attendance session is automatically closed due to missing pings")]
    SessionAutoClockedOut,

    // Leaves
    [Display(Name = "Leave Requested", Description = "Triggered when an employee submits a new leave request")]
    LeaveRequested,

    [Display(
        Name = "Leave Approved",
        Description = "Triggered when a pending leave application is approved by the manager")]
    LeaveApproved,

    [Display(
        Name = "Leave Rejected",
        Description = "Triggered when a pending leave application is declined by the manager")]
    LeaveRejected,

    [Display(
        Name = "Leave Cancelled",
        Description = "Triggered when an employee cancels a submitted or approved leave request")]
    LeaveCancelled,

    [Display(Name = "WFH Requested")] WfhRequested,
    [Display(Name = "WFH Approved")] WfhApproved,
    [Display(Name = "WFH Rejected")] WfhRejected,
    [Display(Name = "WFH Cancelled")] WfhCancelled,

    // Reimbursements
    [Display(
        Name = "Reimbursement Submitted",
        Description = "Triggered when an employee submits an expense reimbursement claim with proof")]
    ReimbursementSubmitted,

    [Display(
        Name = "Reimbursement Approved",
        Description = "Triggered when an expense claim is verified and approved for payroll disbursement")]
    ReimbursementApproved,

    [Display(Name = "Reimbursement Rejected", Description = "Triggered when an expense claim is declined")]
    ReimbursementRejected,

    // FBP
    [Display(
        Name = "FBP Declaration Submitted",
        Description = "Triggered when an employee submits flexible benefit plan component allocations")]
    FbpDeclarationSubmitted,

    [Display(
        Name = "FBP Declaration Approved",
        Description = "Triggered when an employee's flexible benefit plan allocation is confirmed")]
    FbpDeclarationApproved,

    [Display(
        Name = "FBP Declaration Rejected",
        Description = "Triggered when flexible benefit plan allocations are rejected by the payroll team")]
    FbpDeclarationRejected,

    // Tax / POI
    [Display(
        Name = "Tax Declaration Submitted",
        Description = "Triggered when an employee submits investment declarations and statutory proof of investment")]
    TaxDeclarationSubmitted,

    [Display(
        Name = "Tax Declaration Approved",
        Description = "Triggered when tax investment declarations and proofs are verified and accepted")]
    TaxDeclarationApproved,

    [Display(
        Name = "Tax Declaration Rejected",
        Description = "Triggered when tax investment declarations or proofs are rejected")]
    TaxDeclarationRejected,

    // Compensation
    [Display(
        Name = "Salary Revision Created",
        Description = "Triggered when a new salary revision proposal is drafted")]
    SalaryRevisionCreated,

    [Display(
        Name = "Salary Revision Approved",
        Description = "Triggered when a proposed salary revision is approved and scheduled for execution")]
    SalaryRevisionApproved,

    [Display(Name = "Salary Revision Rejected", Description = "Triggered when a proposed salary revision is rejected")]
    SalaryRevisionRejected,

    [Display(
        Name = "Pay Deduction Created",
        Description = "Triggered when a manual pay deduction or Loss of Pay (LOP) penalty is recorded")]
    PayDeductionCreated,

    [Display(
        Name = "Pay Deduction Revoked",
        Description = "Triggered when a manual pay deduction is cancelled or revoked")]
    PayDeductionRevoked,

    // Payroll Runs
    [Display(
        Name = "Payroll Run Paid",
        Description = "Triggered when a payroll cycle disbursement is finalized and marked as paid")]
    PayrollRunPaid,

    [Display(Name = "Resignation Submitted")]
    ResignationSubmitted,

    [Display(Name = "Resignation Approved")]
    ResignationApproved,

    [Display(Name = "Resignation Rejected")]
    ResignationRejected,

    [Display(Name = "Resignation Withdrawn")]
    ResignationWithdrawn,

    [Display(Name = "Resignation WithdrawalRequested")]
    ResignationWithdrawalRequested,

    [Display(Name = "Resignation WithdrawalApproved")]
    ResignationWithdrawalApproved,

    [Display(Name = "Resignation WithdrawalRejected")]
    ResignationWithdrawalRejected,

    AttendanceRegularizationRequested,
    AttendanceRegularizationApproved,
    AttendanceRegularizationRejected,

    [Display(Name = "Announcement Published", Description = "A new announcement is available.")]
    AnnouncementPublished
}

public enum NotificationCategory
{
    Approvals,
    Leave,
    Attendance,
    Payroll,
    CoreHR,
    Announcements,
    System
}

public enum NotificationPriority
{
    Normal,
    High,
    Urgent
}