namespace Seyal.Domain.Entities;

public class InvitationSupervisor : BaseEntity
{
    public Guid InvitationId { get; set; }
    public Invitation Invitation { get; set; } = null!;
    public Guid SupervisorId { get; set; }
    public Employee Supervisor { get; set; } = null!;
    public SupervisorType Type { get; set; }
    public Guid OrganizationId { get; set; }
}