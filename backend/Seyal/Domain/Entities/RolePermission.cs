namespace Seyal.Domain.Entities;

public class RolePermission : BaseEntity, ICanSoftDelete
{
    public Guid RoleId { get; set; }
    public string PermissionName { get; set; } = string.Empty;

    public Role Role { get; set; } = null!;
    public DateTime? DeletedAt { get; set; }
}