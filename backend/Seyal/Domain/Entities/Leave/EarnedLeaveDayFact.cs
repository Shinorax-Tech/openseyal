namespace Seyal.Domain.Entities.Leave;

public enum OshEarnedLeaveDayKind
{
    Neither,
    Worked,
    Layoff,
    MaternityLeave,
    AnnualLeave
}

public sealed class EarnedLeaveDayFact : BaseEntity, IOrgScoped
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public DateOnly Date { get; set; }
    public int Revision { get; set; }
    public OshEarnedLeaveDayKind Kind { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public Guid ReviewedByUserId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? DepartmentId { get; set; }

    Guid? IOrgScoped.EmployeeId => EmployeeId;
    Guid? IOrgScoped.BranchId => BranchId;
}