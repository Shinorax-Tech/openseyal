using System.Text.Json.Serialization;

namespace Seyal.Features.Files.Attachments;

/// <summary>Stable action-denial codes shared with generated API clients.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FileActionDenialCode>))]
public enum FileActionDenialCode
{
    [JsonStringEnumMemberName("record_deleted")]
    RecordDeleted,

    [JsonStringEnumMemberName("employees_manage_required")]
    EmployeesManageRequired,

    [JsonStringEnumMemberName("file_outside_mutation_scope")]
    FileOutsideMutationScope,

    [JsonStringEnumMemberName("file_purpose_not_verifiable")]
    FilePurposeNotVerifiable,

    [JsonStringEnumMemberName("file_already_verified")]
    FileAlreadyVerified,

    [JsonStringEnumMemberName("file_already_rejected")]
    FileAlreadyRejected,

    [JsonStringEnumMemberName("file_delete_forbidden")]
    FileDeleteForbidden,

    [JsonStringEnumMemberName("file_already_processed")]
    FileAlreadyProcessed,

    [JsonStringEnumMemberName("processed_reimbursement_proof")]
    ProcessedReimbursementProof,

    [JsonStringEnumMemberName("processed_leave_proof")]
    ProcessedLeaveProof,

    [JsonStringEnumMemberName("submitted_tax_proof")]
    SubmittedTaxProof
}