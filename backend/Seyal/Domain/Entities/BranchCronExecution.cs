namespace Seyal.Domain.Entities;

public class BranchCronExecution : BaseEntity, IOrgScoped
{
    public Guid BranchId { get; set; }
    public DateOnly LastExecutedDate { get; set; }

    public Branch Branch { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    Guid? IOrgScoped.BranchId => BranchId;
}