using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class OvertimePolicy : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public bool IsEnabled { get; set; } = false;
    public OvertimeCompensationType CompensationType { get; set; } = OvertimeCompensationType.TimeOffInLieu;

    // e.g., 1.5x standard hourly rate
    public decimal PayoutMultiplier { get; set; } = 1.0m;

    // Minimum continuous overtime before it counts
    public int MinimumMinutesToQualify { get; set; } = 30;

    public decimal MaxOvertimeHoursPerMonth { get; set; } = 40m;

    public Organization Organization { get; set; } = null!;

    public Branch? Branch { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }

    // If null, applies to the whole organization. If set, overrides for a specific branch.
    public Guid? BranchId { get; set; }
}