using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Services;

namespace Seyal.Features.Notifications.Templates;

public sealed record TemplateVariable(string Name, string Type, string SampleValue);

public sealed record TemplateEventDefinition(NotificationEventType EventType,
                                             bool OrganizationOnly,
                                             NotificationChannel[] DeliverableChannels,
                                             string DefaultSubjectTemplate,
                                             string DefaultBodyTemplate,
                                             TemplateVariable[] Variables);

public sealed record TemplateCatalogResponse(bool CanManageOrganization, TemplateEventDefinition[] Events);

/// <summary>Variable names and types match the payloads supplied by notification handlers and jobs.</summary>
public static class TemplateCatalog
{
    public static TemplateEventDefinition Get(NotificationEventType type)
    {
        var (subject, body) = SystemNotificationTemplates.Get(type);
        var organizationOnly = type is NotificationEventType.EmployeeInvited;
        NotificationChannel[] channels = type == NotificationEventType.EmployeeInvited
                                             ? [NotificationChannel.Email]
                                             :
                                             [
                                                 NotificationChannel.Email, NotificationChannel.PushApi,
                                                 NotificationChannel.InApp
                                             ];

        return new(type, organizationOnly, channels, subject, body, Variables(type));
    }

    private static TemplateVariable[] Variables(NotificationEventType type)
    {
        string[] names = type switch
        {
            NotificationEventType.AnnouncementPublished => ["Title", "AnnouncementId", "RequiresAcknowledgment"],
            NotificationEventType.EmployeeInvited =>
                ["OrganizationName", "InviterName", "RoleName", "Email", "EmployeeCode"],
            NotificationEventType.EmployeeTerminated => ["EmployeeName", "EmployeeCode", "LastWorkingDay", "Reason"],
            NotificationEventType.EmployeeRestored => ["EmployeeName", "EmployeeCode"],
            NotificationEventType.ManualPunchCreated or NotificationEventType.ManualPunchUpdated =>
                ["Date", "CheckIn", "CheckOut"],
            NotificationEventType.ManualPunchDeleted => ["Date"],
            NotificationEventType.TimesheetOverridden => ["Date", "Status", "HoursObserved"],
            NotificationEventType.SessionAutoClockedOut => ["EmployeeName", "EmployeeCode", "Date", "CheckOutTime"],
            NotificationEventType.LeaveRequested =>
                ["EmployeeName", "EmployeeCode", "StartDate", "EndDate", "TotalDays", "Type"],
            NotificationEventType.LeaveApproved =>
                ["EmployeeName", "EmployeeCode", "StartDate", "EndDate", "TotalDays"],
            NotificationEventType.LeaveRejected =>
                ["EmployeeName", "EmployeeCode", "StartDate", "EndDate", "RejectedReason"],
            NotificationEventType.LeaveCancelled => ["EmployeeName", "StartDate", "EndDate"],
            NotificationEventType.WfhRequested or
                NotificationEventType.WfhApproved or
                NotificationEventType.WfhRejected or
                NotificationEventType.WfhCancelled =>
                ["EmployeeName", "EmployeeCode", "StartDate", "EndDate", "TotalDays", "RejectedReason"],
            NotificationEventType.ReimbursementSubmitted => ["EmployeeName", "ClaimedAmount", "ComponentName"],
            NotificationEventType.ReimbursementApproved => ["ComponentName", "ApprovedAmount"],
            NotificationEventType.ReimbursementRejected => ["ComponentName"],
            NotificationEventType.FbpDeclarationSubmitted => ["EmployeeName", "FiscalYear", "TotalAllocated"],
            NotificationEventType.FbpDeclarationApproved or
                NotificationEventType.FbpDeclarationRejected or
                NotificationEventType.TaxDeclarationApproved or
                NotificationEventType.TaxDeclarationRejected => ["FiscalYear", "Status"],
            NotificationEventType.TaxDeclarationSubmitted => ["EmployeeName", "FiscalYear", "TaxRegime"],
            NotificationEventType.SalaryRevisionCreated => ["EmployeeName", "EffectiveFrom"],
            NotificationEventType.SalaryRevisionApproved => ["EffectiveFrom", "Status"],
            NotificationEventType.SalaryRevisionRejected => ["EmployeeName", "EffectiveFrom", "Status"],
            NotificationEventType.PayDeductionCreated => ["Date", "Days", "Reason"],
            NotificationEventType.PayDeductionRevoked => ["Date", "RevocationReason"],
            NotificationEventType.PayrollRunPaid => ["EmployeeName", "PayPeriodStart", "PayPeriodEnd"],
            NotificationEventType.ResignationSubmitted or
                NotificationEventType.ResignationApproved or
                NotificationEventType.ResignationRejected or
                NotificationEventType.ResignationWithdrawn or
                NotificationEventType.ResignationWithdrawalRequested or
                NotificationEventType.ResignationWithdrawalApproved or
                NotificationEventType.ResignationWithdrawalRejected =>
                ["EmployeeName", "LastWorkingDay", "Reason", "ResignationId"],
            NotificationEventType.AttendanceRegularizationRequested or
                NotificationEventType.AttendanceRegularizationApproved or
                NotificationEventType.AttendanceRegularizationRejected =>
                [
                    "EmployeeName", "RequestId", "Date", "CheckIn", "CheckOut", "Timezone", "Reason", "RejectedReason"
                ],
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "No template payload definition exists.")
        };

        return names.Select(name => new TemplateVariable(
            name,
            name is "TotalDays" or "Amount" ? "number" : "string",
            Sample(name, type))).ToArray();
    }

    private static string Sample(string name, NotificationEventType type)
        => name switch
        {
            "Title" => "Organization update",
            "AnnouncementId" => "01900000-0000-7000-8000-000000000001",
            "RequiresAcknowledgment" => "True",
            "EmployeeName" or "OwnerName" or "InviterName" => "Alex Morgan",
            "EmployeeCode" => "EMP-001",
            "OrganizationName" => "Example Organization",
            "Email" => "alex@example.com",
            "RoleName" => "Employee",
            "PlanName" => "Professional",
            "Type" => "Casual",
            "TotalDays" => "2",
            "Amount" => "1500",
            "Currency" => "INR",
            "ClaimedAmount" or "ApprovedAmount" or "TotalAllocated" => "1,500.00",
            "ComponentName" => "Travel",
            "FiscalYear" => "2026-2027",
            "TaxRegime" => "India New 2026",
            "Date" => type is NotificationEventType.AttendanceRegularizationRequested or
                              NotificationEventType.AttendanceRegularizationApproved or
                              NotificationEventType.AttendanceRegularizationRejected
                          ? "2026-10-14"
                          : "Oct 14, 2026",
            "StartDate" or "PayPeriodStart" or "EffectiveFrom" => "Oct 01, 2026",
            "EndDate" or "PayPeriodEnd" => "Oct 31, 2026",
            "LastWorkingDay" => type == NotificationEventType.EmployeeTerminated ? "Oct 31, 2026" : "2026-10-31",
            "PeriodEnd" => "2026-10-31",
            "CheckIn" => type is NotificationEventType.ManualPunchCreated or NotificationEventType.ManualPunchUpdated
                             ? "09:00 AM"
                             : "2026-10-14 09:00",
            "CheckOut" => type is NotificationEventType.ManualPunchCreated or NotificationEventType.ManualPunchUpdated
                              ? "05:00 PM"
                              : "2026-10-14 17:00",
            "CheckOutTime" => "05:00 PM",
            "Timezone" => "Asia/Kolkata",
            "HoursObserved" => "8.00",
            "Days" => "1.00",
            "Reason" => "Personal reasons",
            "RejectedReason" => "Please review the requested dates.",
            "RevocationReason" => "Correction approved",
            "Status" => type switch
            {
                NotificationEventType.FbpDeclarationRejected or
                    NotificationEventType.SalaryRevisionRejected => "Rejected",
                NotificationEventType.TaxDeclarationRejected => "Rejected/Pending Updates",
                NotificationEventType.TimesheetOverridden => "Present",
                _ => "Approved"
            },
            "RequestId" or "ResignationId" or "TransactionId" => "00000000-0000-0000-0000-000000000001",
            _ => string.Empty
        };
}