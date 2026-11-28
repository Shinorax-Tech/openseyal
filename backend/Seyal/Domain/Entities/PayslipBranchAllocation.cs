namespace Seyal.Domain.Entities;

public class PayslipBranchAllocation : BaseEntity, IHistoricalOrgStamped, IEmployeeDatedRecord
{
    public Guid PaySlipId { get; set; }
    public Guid PaySlipLineItemId { get; set; }
    public DateOnly SegmentStart { get; set; }

    [EmployeeHistoryDate]
    public DateOnly SegmentEnd { get; set; }

    public decimal Amount { get; set; }
    public PaySlip PaySlip { get; set; } = null!;
    public PaySlipLineItem LineItem { get; set; } = null!;
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
}