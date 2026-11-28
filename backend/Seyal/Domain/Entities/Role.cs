namespace Seyal.Domain.Entities;

public class Role : BaseEntity, ICanSoftDelete
{
    public ICollection<InvitationRole> InvitationRoles { get; set; } = [];
    public string Name { get; set; } = string.Empty;
    public bool IsScopedAssignable { get; set; }

    public Organization Organization { get; set; } = null!;

    public ICollection<RolePermission> Permissions { get; set; } = [];
    public ICollection<UserRole> UserRoles { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}