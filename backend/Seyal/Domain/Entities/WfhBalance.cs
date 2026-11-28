using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class WfhBalance : BaseEntity, ICanSoftDelete
{
    public Guid EmployeeId { get; set; }
    public WfhAllocationPeriod Period { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal AllottedDays { get; set; }
    public decimal AdjustmentDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal PendingDays { get; set; }
    public decimal AvailableDays => AllottedDays + AdjustmentDays - UsedDays - PendingDays;
    public Employee Employee { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}