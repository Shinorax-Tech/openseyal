using System.Text.Json.Serialization;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.LeaveManagement;
using Seyal.Features.Payroll.ReimbursementClaims;

namespace Seyal.Features.Approvals;

public enum ApprovalInboxView
{
    Assigned,
    Overrides,
    Reviewed
}

public enum ApprovalDecision
{
    Approve,
    Reject
}

public enum ApprovalFieldType
{
    Text,
    Money,
    Date,
    Boolean
}

public class ApprovalIdRequest
{
    public Guid ApprovalId { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ApprovalDecisionRequest : ApprovalIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";

    public ApprovalDecision? Decision { get; set; }
    public string? Reason { get; set; }
    public ApprovalDecisionTerms? Terms { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ApprovalDecisionTerms
{
    public decimal? ApprovedAmount { get; set; }
    public DateOnly? ApprovedLastWorkingDay { get; set; }
    public bool? WaiveNoticeShortfall { get; set; }
}

public class ApprovalInboxItem : ApprovalResponse
{
    [JsonIgnore]
    public override Guid ApprovalRequestId => TargetRequestId;

    public Guid ApprovalId { get; set; }
    public Guid TargetRequestId { get; set; }
    public ApprovalRequestType RequestType { get; set; }
    public ApprovalPurpose Purpose { get; set; }
    public int RoundNumber { get; set; }
    public bool IsCurrent { get; set; }
    public ApprovalRoundStatus RoundStatus { get; set; }
    public string Status { get; set; } = "";
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public string? EmployeeCode { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Summary { get; set; } = "";

    /// <summary>Parent request xmin; required for overrides. Assigned votes may use their own step token.</summary>
    public string ConcurrencyToken { get; set; } = "";
}

[ApiResource("Approvals", Operations = ApiOps.Read)]
public sealed class ApprovalDetailResponse : ApprovalInboxItem
{
    public ApprovalEvidence Evidence { get; set; } = null!;
    public ApprovalTermsResponse Terms { get; set; } = null!;
    public List<ApprovalFieldDescriptor> DecisionFields { get; set; } = [];
}

public sealed record ApprovalTermsResponse(bool Fixed,
                                           decimal? ApprovedAmount,
                                           DateOnly? ApprovedLastWorkingDay,
                                           bool? WaiveNoticeShortfall);

// Value properties are typed so generated clients never need to serialize arbitrary object values.
public sealed record ApprovalFieldDescriptor(string Key,
                                             string Label,
                                             ApprovalFieldType Type,
                                             ApprovalDecision Decision,
                                             bool Override,
                                             bool Required,
                                             bool ReadOnly,
                                             decimal? MoneyValue = null,
                                             DateOnly? DateValue = null,
                                             bool? BooleanValue = null,
                                             decimal? Minimum = null,
                                             decimal? Maximum = null,
                                             CurrencyCode? Currency = null,
                                             int? MaximumLength = null);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind"), JsonDerivedType(typeof(LeaveApprovalEvidence), "Leave"),
 JsonDerivedType(typeof(WfhApprovalEvidence), "Wfh"),
 JsonDerivedType(typeof(RegularizationApprovalEvidence), "AttendanceRegularization"),
 JsonDerivedType(typeof(ReimbursementApprovalEvidence), "ReimbursementClaim"),
 JsonDerivedType(typeof(ResignationApprovalEvidence), "Resignation")]
public abstract record ApprovalEvidence;

public sealed record LeaveApprovalEvidence(EmployeeLeaveRequestResponse Request) : ApprovalEvidence;

public sealed record WfhApprovalEvidence(WfhRequestResponse Request) : ApprovalEvidence;

public sealed record RegularizationApprovalEvidence(RegularizationResponse Request) : ApprovalEvidence;

public sealed record ReimbursementApprovalEvidence(ReimbursementClaimResponse Request) : ApprovalEvidence;

public sealed record ResignationApprovalEvidence(ResignationResponse Request) : ApprovalEvidence;