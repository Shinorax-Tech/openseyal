namespace Seyal.Domain.Entities;

public enum SupervisorType
{
    Primary,
    Secondary
}

public class EmployeeSupervisor : BaseEntity, ICanSoftDelete
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Guid SupervisorId { get; set; }
    public Employee Supervisor { get; set; } = null!;
    public SupervisorType Type { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed record SupervisorSummary(Guid EmployeeId, string Name, SupervisorType Type);