using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Leave;

public class LeavePolicy : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Branch? Branch { get; set; }

    public LeavePolicyType Type { get; set; }

    public decimal AccrualRate { get; set; }

    public AccrualFrequency Frequency { get; set; }

    public decimal MaxBalance { get; set; }

    public decimal MaxCarryForward { get; set; }

    public int ResetMonth { get; set; } = 1;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }

    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}