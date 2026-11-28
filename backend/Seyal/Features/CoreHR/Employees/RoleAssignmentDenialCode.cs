using System.Text.Json.Serialization;

namespace Seyal.Features.CoreHR.Employees;

[JsonConverter(typeof(JsonStringEnumConverter<RoleAssignmentDenialCode>))]
public enum RoleAssignmentDenialCode
{
    [JsonStringEnumMemberName("role_assignments_manage_required")]
    RoleAssignmentsManageRequired,

    [JsonStringEnumMemberName("delegated_self_edit_forbidden")]
    DelegatedSelfEditForbidden,

    [JsonStringEnumMemberName("employee_outside_management_scope")]
    EmployeeOutsideManagementScope,

    [JsonStringEnumMemberName("global_grant_requires_global_roles_manage")]
    GlobalGrantRequiresGlobalRolesManage,

    [JsonStringEnumMemberName("direct_reports_grant_requires_global_roles_manage")]
    DirectReportsGrantRequiresGlobalRolesManage,

    [JsonStringEnumMemberName("role_not_scoped_assignable")]
    RoleNotScopedAssignable,

    [JsonStringEnumMemberName("grant_outside_management_scope")]
    GrantOutsideManagementScope,

    [JsonStringEnumMemberName("role_permissions_outside_management_scope")]
    RolePermissionsOutsideManagementScope,

    [JsonStringEnumMemberName("last_global_admin")]
    LastGlobalAdmin,

    [JsonStringEnumMemberName("grant_unavailable")]
    GrantUnavailable
}