namespace Seyal.Domain.Entities;

public class BranchEmployeeCodeSequence : BaseEntity, IOrgScoped
{
    public Guid BranchId { get; set; }
    public int LastSequenceNumber { get; set; } = 0;

    public Branch Branch { get; set; } = null!;
    public Organization Organization { get; set; } = null!;

    public Guid OrganizationId { get; set; }
    Guid? IOrgScoped.BranchId => BranchId;
}