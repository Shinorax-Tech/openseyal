namespace Seyal.Domain.Entities.Leave;

public sealed class OshLeaveRegisterEntry : BaseEntity, IOrgScoped
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public int Year { get; set; }
    public int Revision { get; set; }
    public Guid ReviewedByUserId { get; set; }
    public string RecordJson { get; set; } = "{}";
    public Guid OrganizationId { get; set; }
    public Guid? DepartmentId { get; set; }

    Guid? IOrgScoped.BranchId => BranchId;
    Guid? IOrgScoped.EmployeeId => EmployeeId;
}