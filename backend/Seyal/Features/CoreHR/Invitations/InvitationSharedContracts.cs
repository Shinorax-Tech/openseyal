using Seyal.Domain.Enums;

namespace Seyal.Features.CoreHR.Invitations;

[ApiResource("Invitations")]
public class InvitationResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public InitialAssignmentInput? InitialAssignment { get; set; }
    public List<OnboardingRoleResponse> RoleAssignments { get; set; } = [];
    public List<OnboardingSupervisorInput> Supervisors { get; set; } = [];
    public Guid? BranchId { get; set; }
    public DateOnly? JoinedAt { get; set; }
    public string? BranchName { get; set; }
    public string? CustomEmployeeCode { get; set; }
    public Guid InvitedById { get; set; }
    public string InvitedByName { get; set; } = string.Empty;
    public InvitationStatus Status { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}