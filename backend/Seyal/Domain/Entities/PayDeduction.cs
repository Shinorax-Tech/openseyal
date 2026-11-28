namespace Seyal.Domain.Entities;

public class PayDeduction : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    [EmployeeHistoryDate]
    public DateOnly Date { get; set; }

    public decimal Days { get; set; } = 1m; // Allows half-day deductions (0.5)
    public string? Reason { get; set; }

    // Revocation Tracking
    public bool IsRevoked { get; set; } = false;
    public DateTime? RevokedAt { get; set; }
    public Guid? RevokedById { get; set; }
    public string? RevocationReason { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Employee? RevokedBy { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}