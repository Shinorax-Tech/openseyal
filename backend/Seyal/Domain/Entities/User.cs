namespace Seyal.Domain.Entities;

public class User : BaseEntity, ICanSoftDelete
{
    public long AuthorizationRevision { get; set; }
    public string ClerkId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;

    // Foreign Keys
    public Guid OrganizationId { get; set; }

    // Navigations
    public Organization Organization { get; set; } = null!;
    public Organization? OwnedOrganization { get; set; }
    public Contact? Contact { get; set; }
    public Employee? Employee { get; set; }
    public ProfileImage? ProfileImage { get; set; }
    public ICollection<Invitation> Invitations { get; set; } = [];
    public ICollection<AuditLog> AuditLogs { get; set; } = [];
    public ICollection<UserRole> Roles { get; set; } = [];
    public DateTime? DeletedAt { get; set; }
}