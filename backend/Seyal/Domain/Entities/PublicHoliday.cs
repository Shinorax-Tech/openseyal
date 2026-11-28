using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class PublicHoliday : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }

    public PublicHolidayType Type { get; set; } = PublicHolidayType.Mandatory;

    public Organization Organization { get; set; } = null!;
    public Branch? Branch { get; set; }
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Guid? BranchId { get; set; }
}