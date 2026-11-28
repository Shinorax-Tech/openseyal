using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class PaySlipLineItem : BaseEntity, ICanSoftDelete
{
    public Guid? AttributionBranchId { get; set; }
    public DateOnly? AttributionDate { get; set; }
    public Guid? SalaryRevisionId { get; set; }
    public Guid PaySlipId { get; set; }
    public Guid? ReferenceComponentId { get; set; } // Points to Earning/Deduction/Reimb/Benefit ID based on Type
    public string ComponentName { get; set; } = string.Empty;
    public PayslipLineItemType ComponentType { get; set; }
    public decimal Amount { get; set; }
    public bool IsArrears { get; set; }
    public decimal YtdAmount { get; set; }

    public PaySlip PaySlip { get; set; } = null!;
    public Organization Organization { get; set; } = null!;
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}