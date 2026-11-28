using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class ReimbursementClaim : ApprovalRequestBase
{
    public Guid ReimbursementComponentId { get; set; }
    public string ClaimNumber { get; set; } = string.Empty;

    [EmployeeHistoryDate]
    public DateOnly ClaimDate { get; set; }

    public decimal ClaimedAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public Guid? ReservationBalanceId { get; set; }
    public ReimbursementBalance? ReservationBalance { get; set; }
    public decimal ReservedAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public Guid? ProofFileId { get; set; }

    public Organization Organization { get; set; } = null!;
    public ReimbursementComponent ReimbursementComponent { get; set; } = null!;
    public File? ProofFile { get; set; }
}