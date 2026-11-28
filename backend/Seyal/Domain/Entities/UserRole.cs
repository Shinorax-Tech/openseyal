using System.ComponentModel.DataAnnotations.Schema;

namespace Seyal.Domain.Entities;

public class UserRole : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Department? Department { get; set; }
    public bool DirectReportsOnly { get; set; }

    [NotMapped]
    public RoleScopeKind ScopeKind
        => DirectReportsOnly ? RoleScopeKind.DirectReports :
           DepartmentId.HasValue ? RoleScopeKind.Department :
           BranchId.HasValue ? RoleScopeKind.Branch : RoleScopeKind.Global;

    public Branch? Branch { get; set; }

    public User User { get; set; } = null!;
    public Role Role { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
}

public enum RoleScopeKind
{
    Global,
    Branch,
    Department,
    DirectReports
}