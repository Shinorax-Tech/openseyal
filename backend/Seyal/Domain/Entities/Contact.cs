namespace Seyal.Domain.Entities;

public class Contact : BaseEntity, ICanSoftDelete
{
    // Polymorphic-ish Foreign Keys
    public Guid? UserId { get; set; }
    public Guid? EmployeeId { get; set; }

    // Explicit link when the Contact represents the Organization's main public profile
    public Guid? TargetOrganizationId { get; set; }

    public string Phone { get; set; } = string.Empty;
    public string? AlternatePhone { get; set; }
    public string Email { get; set; } = string.Empty;

    // Navigations
    public User? User { get; set; }
    public Employee? Employee { get; set; }
    public Organization? TargetOrganization { get; set; }

    // Organization Navigation
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}