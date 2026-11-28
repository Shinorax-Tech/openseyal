namespace Seyal.Domain.Entities.Payroll;

public class ReimbursementBalance : BaseEntity, ICanSoftDelete
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public Guid ReimbursementComponentId { get; set; }
    public ReimbursementComponent ReimbursementComponent { get; set; } = null!;

    public FiscalPeriod FiscalPeriod { get; set; } = new();

    public decimal TotalAllotted { get; set; }

    public decimal ClaimedSoFar { get; set; }

    public decimal PendingAmount { get; set; }

    public decimal AvailableBalance => TotalAllotted - ClaimedSoFar - PendingAmount;
    public Organization Organization { get; set; } = null!;

    public Guid OrganizationId { get; set; }

    public DateTime? DeletedAt { get; set; }
}