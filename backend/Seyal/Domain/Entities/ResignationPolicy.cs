namespace Seyal.Domain.Entities;

public class ResignationPolicy : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Organization Organization { get; set; } = null!;
    public Branch? Branch { get; set; }
    public int RequiredNoticeDays { get; set; } = 30;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }
}