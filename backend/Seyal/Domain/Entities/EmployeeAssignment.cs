namespace Seyal.Domain.Entities;

public class EmployeeAssignment : BaseEntity, IOrgScoped
{
    public Guid EmployeeId { get; set; }

    public Guid BranchId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime? LeaveBalancesSyncedAt { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? WorkWeekProfileId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Branch Branch { get; set; } = null!;
    public Department? Department { get; set; }
    public Designation? Designation { get; set; }
    public Shift? Shift { get; set; }
    public WorkWeekProfile? WorkWeekProfile { get; set; }
    public Guid OrganizationId { get; set; }
    Guid? IOrgScoped.BranchId => BranchId;
    public Guid? DepartmentId { get; set; }
    Guid? IOrgScoped.EmployeeId => EmployeeId;
}