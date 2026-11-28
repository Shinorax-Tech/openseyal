using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class LeaveRequest : ApprovalRequestBase
{
    [EmployeeHistoryDate]
    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    /// <summary>Optional UTC boundaries for a timed half-day absence. Legacy half-days have no bounds.</summary>
    public DateTime? PartialStartAt { get; set; }

    public DateTime? PartialEndAt { get; set; }

    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public LeaveType Type { get; set; } = LeaveType.Unpaid;

    public Guid? ProofId { get; set; }
    public File? Proof { get; set; }

    public Organization Organization { get; set; } = null!;
}