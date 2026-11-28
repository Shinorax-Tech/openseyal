using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Payroll;

public class SalaryRevisionComponentSnapshot
{
    public Guid ComponentId { get; set; }
    public PayslipLineItemType ComponentType { get; set; }
    public ComponentValueType CalculationType { get; set; }
    public decimal Value { get; set; }
}