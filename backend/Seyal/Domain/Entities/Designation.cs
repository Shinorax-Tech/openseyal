namespace Seyal.Domain.Entities;

public class Designation : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Title { get; set; } = string.Empty;
    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public Guid? ParentDesignationId { get; set; }

    public Organization Organization { get; set; } = null!;
    public Designation? ParentDesignation { get; set; }
    public ProfileImage? ProfileImage { get; set; }

    public ICollection<Designation> SubDesignations { get; set; } = [];
    public ICollection<EmployeeAssignment> Assignments { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    Guid? IOrgScoped.BranchId => Department?.BranchId;
    Guid? IOrgScoped.DepartmentId => DepartmentId;
}