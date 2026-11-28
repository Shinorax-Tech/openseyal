using System.Text.Json.Serialization;

namespace Seyal.Features.Approvals;

/// <summary>Stable configuration action-denial codes exposed to generated API clients.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ApprovalConfigurationDenialCode>))]
public enum ApprovalConfigurationDenialCode
{
    [JsonStringEnumMemberName("organization_default_requires_global_approvals_manage")]
    OrganizationDefaultRequiresGlobalApprovalsManage,

    [JsonStringEnumMemberName("approval_configuration_outside_management_scope")]
    ApprovalConfigurationOutsideManagementScope,

    [JsonStringEnumMemberName("invalid_employee")]
    InvalidEmployee,

    [JsonStringEnumMemberName("invalid_department")]
    InvalidDepartment,

    [JsonStringEnumMemberName("record_deleted")]
    RecordDeleted
}