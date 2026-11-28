using System.Collections.Frozen;

namespace Seyal.Domain.Constants;

[AttributeUsage(AttributeTargets.Field)]
public sealed class PermissionAttribute(string displayName, string description) : Attribute
{
    public string DisplayName { get; } = displayName;
    public string Description { get; } = description;
}

public sealed record PermissionDefinition(string Id, string DisplayName, string Description);

public static class AppPermissions
{
    [Permission("Manage Approval Rules", "Manage scoped approval configurations.")]
    public const string ApprovalsManage = "approvals.manage";

    [Permission("Override Approval", "Finalize approval rounds with an audited reason.")]
    public const string ApprovalsOverride = "approvals.override";

    [Permission("Manage Organization Settings", "Manage organization profile, settings, and branches.")]
    public const string OrganizationManage = "organization.manage";

    [Permission("Manage Departments", "Manage departments within the organization.")]
    public const string DepartmentsManage = "departments.manage";

    [Permission("Manage Designations", "Manage designations and reporting hierarchy.")]
    public const string DesignationsManage = "designations.manage";

    [Permission("Read Employee Profiles", "View employee profiles and directories.")]
    public const string EmployeesRead = "employees.read";

    [Permission("Manage Employees", "Add, update, and manage employee records.")]
    public const string EmployeesManage = "employees.manage";

    [Permission("Manage Roles & Permissions", "Manage roles and permissions.")]
    public const string RolesManage = "roles.manage";

    [Permission("Assign Branch Roles", "Assign eligible roles within authorized branches.")]
    public const string RoleAssignmentsManage = "role_assignments.manage";

    [Permission("Read System Audit Logs", "View system audit logs.")]
    public const string AuditLogsRead = "audit_logs.read";

    [Permission("Read Attendance", "View attendance records and timesheets.")]
    public const string AttendanceRead = "attendance.read";

    [Permission("Manage Attendance Policies", "Manage attendance policies, shifts, and manual punches.")]
    public const string AttendanceManage = "attendance.manage";

    [Permission("Manage Public Holidays", "Manage public holidays.")]
    public const string PublicHolidaysManage = "public_holidays.manage";

    [Permission("Manage Pay Deductions", "Manage manual pay deductions (Loss of Pay).")]
    public const string PayDeductionsManage = "pay_deductions.manage";

    [Permission("Read Resignations", "View resignations in authorized branches.")]
    public const string ResignationsRead = "resignations.read";

    [Permission("Approve Resignations", "Review resignations and withdrawals.")]
    public const string ResignationsApprove = "resignations.approve";

    [Permission("Manage Resignation Policies", "Manage organization and branch notice policies.")]
    public const string ResignationsManage = "resignations.manage";

    [Permission("Read Leaves", "View leave requests and balances.")]
    public const string LeavesRead = "leaves.read";

    [Permission("Approve Leaves", "Approve or reject leave requests.")]
    public const string LeavesApprove = "leaves.approve";

    [Permission("Manage Leave Policies", "Manage leave policies and adjust balances manually.")]
    public const string LeavesManage = "leaves.manage";

    [Permission("Read Reimbursement Claims", "View reimbursement claims.")]
    public const string ReimbursementsRead = "reimbursements.read";

    [Permission("Approve Reimbursement Claims", "Approve or reject reimbursement claims.")]
    public const string ReimbursementsApprove = "reimbursements.approve";

    [Permission("Manage Reimbursement Policies", "Manage reimbursement policies and components.")]
    public const string ReimbursementsManage = "reimbursements.manage";

    [Permission("Read Payslips & Payroll", "View payslips and payroll reports.")]
    public const string PayrollRead = "payroll.read";

    [Permission("Manage Payroll Components", "Manage salary components, pay schedules, and deductions.")]
    public const string PayrollManage = "payroll.manage";

    [Permission("Approve Payroll Documents", "Approve or reject salary revisions and FBP declarations.")]
    public const string PayrollApprove = "payroll.approve";

    [Permission("Approve Tax Declarations", "Approve or reject employee tax declarations and proofs of investment.")]
    public const string TaxDeclarationsApprove = "tax_declarations.approve";

    [Permission("Execute Payroll Runs", "Execute and finalize payroll runs.")]
    public const string PayrollRun = "payroll.run";

    [Permission(
        "Manage Notification Templates",
        "Manage organization-wide and branch-specific notification templates.")]
    public const string NotificationTemplatesManage = "notification_templates.manage";

    [Permission("Manage Branch Notifications", "Manage and override notification preferences at the branch level.")]
    public const string BranchNotificationsManage = "branch_notifications.manage";

    [Permission("Manage Announcements", "Publish and manage announcements within authorized audiences.")]
    public const string AnnouncementsManage = "announcements.manage";

    public static IReadOnlyDictionary<string, PermissionDefinition> Catalog { get; } = BuildCatalog();
    public static IReadOnlySet<string> All { get; } = Catalog.Keys.ToFrozenSet(StringComparer.Ordinal);

    public static IReadOnlyList<string> HrManager { get; } = Array.AsReadOnly<string>(
    [
        AnnouncementsManage, ApprovalsManage, ApprovalsOverride, EmployeesRead, EmployeesManage,
        DepartmentsManage, DesignationsManage, LeavesRead, LeavesApprove,
        LeavesManage, AttendanceRead, AttendanceManage, PublicHolidaysManage,
        PayDeductionsManage, ReimbursementsRead, ReimbursementsManage, ReimbursementsApprove,
        PayrollRead, PayrollManage, PayrollApprove, TaxDeclarationsApprove,
        ResignationsRead, ResignationsApprove, ResignationsManage
    ]);

    private static FrozenDictionary<string, PermissionDefinition> BuildCatalog()
    {
        var definitions = typeof(AppPermissions).GetFields(BindingFlags.Public | BindingFlags.Static)
                                                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                                                .Select(f =>
                                                {
                                                    var metadata =
                                                        f.GetCustomAttribute<PermissionAttribute>() ??
                                                        throw new InvalidOperationException(
                                                            $"Missing permission metadata: {f.Name}.");
                                                    var id = (string)f.GetRawConstantValue()!;

                                                    if (string.IsNullOrWhiteSpace(metadata.DisplayName) ||
                                                        string.IsNullOrWhiteSpace(metadata.Description))
                                                    {
                                                        throw new InvalidOperationException(
                                                            $"Empty permission metadata: {f.Name}.");
                                                    }

                                                    return new PermissionDefinition(
                                                        id,
                                                        metadata.DisplayName,
                                                        metadata.Description);
                                                });

        return definitions.ToFrozenDictionary(p => p.Id, StringComparer.Ordinal);
    }
}