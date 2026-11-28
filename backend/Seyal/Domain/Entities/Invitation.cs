using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class Invitation : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public string Token { get; set; } = string.Empty;

    public Guid InvitedById { get; set; }
    public Guid? DesignationId { get; set; }
    public Guid? ShiftId { get; set; }
    public Guid? WorkWeekProfileId { get; set; }
    public Department Department { get; set; } = null!;
    public Designation Designation { get; set; } = null!;
    public Shift Shift { get; set; } = null!;
    public WorkWeekProfile WorkWeekProfile { get; set; } = null!;
    public ICollection<InvitationRole> RoleAssignments { get; set; } = [];
    public ICollection<InvitationSupervisor> Supervisors { get; set; } = [];
    public string? CustomEmployeeCode { get; set; }
    public DateOnly? JoinedAt { get; set; }

    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public User InvitedBy { get; set; } = null!;
    public Organization Organization { get; set; } = null!;
    public Branch? Branch { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? BranchId { get; set; }
}