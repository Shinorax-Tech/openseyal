namespace Seyal.Domain.Entities.Payroll;

public class FbpAllocationSnapshot
{
    public Guid ReimbursementComponentId { get; set; }
    public decimal DeclaredAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
}