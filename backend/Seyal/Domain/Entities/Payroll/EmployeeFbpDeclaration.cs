using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class EmployeeFbpDeclaration : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped
{
    public const int MaxRejectionReasonLength = 2000;

    public string? RejectionReason { get; set; }
    public FiscalPeriod FiscalPeriod { get; set; } = new();
    public FbpDeclarationStatus Status { get; set; } = FbpDeclarationStatus.Draft;
    public decimal TotalFbpPool { get; set; }
    public decimal TotalAllocated { get; set; }
    public List<FbpAllocationSnapshot> Allocations { get; set; } = [];

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}