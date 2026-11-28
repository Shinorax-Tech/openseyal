using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class SalaryEarning : BaseEntity, ICanSoftDelete
{
    public Guid SalaryId { get; set; }
    public Guid EarningComponentId { get; set; }
    public ComponentValueType CalculationType { get; set; }
    public decimal Value { get; set; }

    public Salary Salary { get; set; } = null!;
    public EarningComponent EarningComponent { get; set; } = null!;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}