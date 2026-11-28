namespace Seyal.Domain.Entities.Leave;

public sealed class EarnedLeaveBenefitCheckpoint : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateOnly ProcessedThrough { get; set; }
    public Guid OrganizationId { get; set; }
}