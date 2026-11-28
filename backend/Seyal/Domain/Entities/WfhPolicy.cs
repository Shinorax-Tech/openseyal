using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class WfhPolicy : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public bool IsEnabled { get; set; } = true;
    public WfhAllocationPeriod Period { get; set; } = WfhAllocationPeriod.Monthly;
    public int ResetMonth { get; set; } = 1;
    public decimal AllottedDays { get; set; }
    public bool AllowHalfDay { get; set; } = true;
    public int MinimumNoticeDays { get; set; }
    public int? AllowConsecutiveDaysLimit { get; set; }
    public bool RequireManagerApproval { get; set; } = true;
    public Organization Organization { get; set; } = null!;
    public Branch? Branch { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}