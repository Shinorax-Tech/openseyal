using Seyal.Domain.Entities.Approvals;

namespace Seyal.Domain.Entities;

/// <summary>Shared ownership and final-decision audit for employee approval requests.</summary>
public abstract class ApprovalRequestBase : BaseEntity, ICanSoftDelete, IApprovalRequest,
                                            IEmployeeDatedRecord
{
    public Employee Employee { get; set; } = null!;

    /// <summary>The finalizing actor; individual reviewer decisions are retained in ApprovalRounds.</summary>
    public Guid? ApprovedById { get; set; }

    public Employee? ApprovedBy { get; set; }

    /// <summary>Final approval time after all required decisions, or an explicit override.</summary>
    public DateTime? ApprovedAt { get; set; }

    public Guid? RejectedById { get; set; }
    public Employee? RejectedBy { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectedReason { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public ICollection<ApprovalRound> ApprovalRounds { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}