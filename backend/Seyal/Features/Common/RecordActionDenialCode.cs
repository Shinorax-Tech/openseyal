using System.Text.Json.Serialization;

namespace Seyal.Features.Common;

[JsonConverter(typeof(JsonStringEnumConverter<RecordActionDenialCode>))]
public enum RecordActionDenialCode
{
    [JsonStringEnumMemberName("record_deleted")]
    RecordDeleted,

    [JsonStringEnumMemberName("record_not_deleted")]
    RecordNotDeleted,

    [JsonStringEnumMemberName("management_permission_required")]
    ManagementPermissionRequired,

    [JsonStringEnumMemberName("outside_management_scope")]
    OutsideManagementScope,

    [JsonStringEnumMemberName("session_overlap")]
    SessionOverlap,

    [JsonStringEnumMemberName("balance_already_exists")]
    BalanceAlreadyExists,

    [JsonStringEnumMemberName("leave_encashment_in_progress")]
    LeaveEncashmentInProgress,

    [JsonStringEnumMemberName("statutory_leave_balance")]
    StatutoryLeaveBalance
}

internal static class RecordActionRules
{
    public static RecordActionDenialCode? Active(DateTime? deletedAt, bool actorAllowed, bool inScope)
        => deletedAt.HasValue ? RecordActionDenialCode.RecordDeleted :
           !actorAllowed ? RecordActionDenialCode.ManagementPermissionRequired :
           !inScope ? RecordActionDenialCode.OutsideManagementScope : null;

    public static RecordActionDenialCode? Restore(DateTime? deletedAt,
                                                  bool actorAllowed,
                                                  bool inScope,
                                                  RecordActionDenialCode? conflict = null)
        => !deletedAt.HasValue ? RecordActionDenialCode.RecordNotDeleted :
           !actorAllowed ? RecordActionDenialCode.ManagementPermissionRequired :
           !inScope ? RecordActionDenialCode.OutsideManagementScope : conflict;
}