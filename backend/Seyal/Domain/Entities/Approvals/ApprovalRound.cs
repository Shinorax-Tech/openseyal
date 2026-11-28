using Seyal.Domain.Entities.Payroll;

namespace Seyal.Domain.Entities.Approvals;

public interface IApprovalRequest : IHistoricalOrgStamped
{
    Guid Id { get; set; }
    ICollection<ApprovalRound> ApprovalRounds { get; set; }
}

public class ApprovalRound : BaseEntity, IHistoricalOrgStamped
{
    public Employee Employee { get; set; } = null!;
    public ApprovalRequestType RequestType { get; set; }
    public Guid TargetRequestId { get; set; }
    public ApprovalPurpose Purpose { get; set; }
    public int Number { get; set; }
    public bool IsCurrent { get; set; } = true;
    public ApprovalRoundStatus Status { get; set; }
    public string ConfigurationSnapshot { get; set; } = "";
    public bool TermsFixed { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public DateOnly? ApprovedLastWorkingDay { get; set; }
    public bool WaiveNoticeShortfall { get; set; }
    public Guid? OverrideActorEmployeeId { get; set; }
    public string? OverrideReason { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? LeaveRequestId { get; set; }
    public LeaveRequest? LeaveRequest { get; set; }
    public Guid? WfhRequestId { get; set; }
    public WfhRequest? WfhRequest { get; set; }
    public Guid? RegularizationRequestId { get; set; }
    public AttendanceRegularizationRequest? RegularizationRequest { get; set; }
    public Guid? ReimbursementClaimId { get; set; }
    public ReimbursementClaim? ReimbursementClaim { get; set; }
    public Guid? ResignationRequestId { get; set; }
    public ResignationRequest? ResignationRequest { get; set; }
    public ICollection<RequestApprovalStep> Steps { get; set; } = [];
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid OrganizationId { get; set; }
}

public class RequestApprovalStep : BaseEntity, IHistoricalOrgStamped
{
    public Guid ApprovalRoundId { get; set; }
    public ApprovalRound Round { get; set; } = null!;
    public Guid ApproverEmployeeId { get; set; }
    public Employee ApproverEmployee { get; set; } = null!;
    public string ApproverName { get; set; } = "";
    public string? DesignationTitle { get; set; }
    public ApprovalStepSource Source { get; set; }
    public string ApproverTitle { get; set; } = "";
    public ApprovalStepStatus Status { get; set; }
    public DateTime? DecisionAt { get; set; }
    public Guid? DecisionActorEmployeeId { get; set; }
    public string? Comments { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public Guid OrganizationId { get; set; }
}