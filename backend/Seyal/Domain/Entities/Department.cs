namespace Seyal.Domain.Entities;

public class Department : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Name { get; set; } = string.Empty;

    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public Organization Organization { get; set; } = null!;
    public ProfileImage? ProfileImage { get; set; }

    public ICollection<Designation> Designations { get; set; } = [];
    public ICollection<EmployeeAssignment> Assignments { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    Guid? IOrgScoped.DepartmentId => Id;

    Guid? IOrgScoped.BranchId => BranchId;
}