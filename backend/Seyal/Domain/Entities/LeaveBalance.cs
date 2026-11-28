using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class LeaveBalance : BaseEntity, ICanSoftDelete
{
    public Guid EmployeeId { get; set; }

    public LeaveType LeaveType { get; set; } = LeaveType.Earned;
    public decimal Balance { get; set; } = 0m;
    public decimal PendingDays { get; set; }
    public DateOnly? LastAccrualDate { get; set; }

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}