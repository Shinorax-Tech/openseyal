using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class AuditLog : BaseEntity, IOrgScoped
{
    public Guid? UserId { get; set; }

    public AuditActionType ActionType { get; set; }
    public string? Summary { get; set; }
    public string? EntityId { get; set; }
    public string? EntityType { get; set; }

    /// <summary>
    /// Stores the JSON representation of the changes
    /// </summary>
    public string? Changes { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee? Employee { get; set; }
    public User? User { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? BranchId { get; set; }
}