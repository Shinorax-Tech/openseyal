namespace Seyal.Domain.Entities.Leave;

public sealed class StatutoryLeaveReviewIssue : BaseEntity, IOrgScoped
{
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int AssessmentYear { get; set; }
    public EarnedLeaveRegime? Regime { get; set; }
    public DateOnly Through { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime? ResolvedAt { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? DepartmentId { get; set; }

    Guid? IOrgScoped.BranchId => BranchId;
    Guid? IOrgScoped.EmployeeId => EmployeeId;
}