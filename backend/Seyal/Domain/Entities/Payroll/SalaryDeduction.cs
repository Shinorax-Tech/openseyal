namespace Seyal.Domain.Entities.Payroll;

public class SalaryDeduction : BaseEntity, ICanSoftDelete
{
    public Guid SalaryId { get; set; }
    public Guid DeductionComponentId { get; set; }
    public decimal Value { get; set; }

    public Salary Salary { get; set; } = null!;
    public DeductionComponent DeductionComponent { get; set; } = null!;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}