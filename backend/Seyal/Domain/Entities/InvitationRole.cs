namespace Seyal.Domain.Entities;

public class InvitationRole : BaseEntity
{
    public Guid InvitationId { get; set; }
    public Invitation Invitation { get; set; } = null!;
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public Guid? BranchId { get; set; }
    public Branch? Branch { get; set; }
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool DirectReportsOnly { get; set; }
    public Guid OrganizationId { get; set; }
}